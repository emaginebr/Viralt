namespace Viralt.DTO.Settings
{
    /// <summary>MCP server data shown by the panel (section <c>Mcp</c>, env var <c>Mcp__PublicUrl</c>, feature 013).</summary>
    public class McpSettings
    {
        public const string SECTION = "Mcp";

        /// <summary>
        /// Public address of the MCP endpoint, e.g. <c>https://viralt.emagine.com.br/mcp</c> (local
        /// <c>http://localhost:5100/mcp</c>). Empty by default: the panel then shows no address.
        /// </summary>
        public string PublicUrl { get; set; } = string.Empty;
    }
}
