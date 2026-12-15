namespace Viralt.E2ETests.Infrastructure;

/// <summary>
/// <c>[Fact]</c> that is Skipped when <c>E2E__BaseUrl</c> is not set: <c>dotnet test</c> without a target
/// never opens a browser nor calls any environment.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class E2EFactAttribute : FactAttribute
{
    public E2EFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(E2ESettings.BASE_URL_VARIABLE)))
            Skip = $"{E2ESettings.BASE_URL_VARIABLE} não definida: teste E2E ignorado.";
    }
}
