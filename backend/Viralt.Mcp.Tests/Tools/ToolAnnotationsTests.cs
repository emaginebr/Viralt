using System.Reflection;
using ModelContextProtocol.Server;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T033/T037 (FR-020) — annotations of every tool as in the contract: <c>readOnlyHint</c> on reads,
/// <c>destructiveHint</c> on the tools marked <b>D</b> and neither on the other writes.
/// </summary>
public class ToolAnnotationsTests
{
    internal static IReadOnlyDictionary<string, McpServerToolAttribute> Attributes() =>
        typeof(ToolBase).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() != null)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>())
            .Where(a => a != null)
            .ToDictionary(a => a!.Name!, a => a!);

    public static TheoryData<string> ReadTools() => Data(ContractTools.ReadOnly);
    public static TheoryData<string> DestructiveTools() => Data(ContractTools.Destructive);
    public static TheoryData<string> WriteTools() => Data(ContractTools.Write);

    private static TheoryData<string> Data(IEnumerable<string> names)
    {
        var data = new TheoryData<string>();
        foreach (var name in names)
            data.Add(name);
        return data;
    }

    [Theory]
    [MemberData(nameof(ReadTools))]
    public void ReadTool_ShouldBeReadOnlyAndIdempotent(string name)
    {
        var attribute = Attributes()[name];

        attribute.ReadOnly.Should().BeTrue($"{name} is a read in the contract");
        attribute.Idempotent.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(DestructiveTools))]
    public void DestructiveTool_ShouldBeMarkedDestructive(string name)
    {
        var attribute = Attributes()[name];

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeTrue($"{name} is marked D in the contract (FR-020)");
    }

    [Theory]
    [MemberData(nameof(WriteTools))]
    public void WriteTool_ShouldNotBeReadOnlyNorDestructive(string name)
    {
        var attribute = Attributes()[name];

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeFalse($"{name} is a non-destructive write in the contract");
    }

    [Fact]
    public void DestructiveTools_ShouldWarnInTheDescription()
    {
        var methods = typeof(ToolBase).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods())
            .Where(m => m.GetCustomAttribute<McpServerToolAttribute>() is { } a && ContractTools.Destructive.Contains(a.Name));

        foreach (var method in methods)
            method.GetCustomAttribute<System.ComponentModel.DescriptionAttribute>()!.Description
                .Should().StartWith("DESTRUCTIVE", method.Name);
    }
}
