using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LeanTesting.CodeAnalysis;

/// <summary>JSON helpers shared by the writers.</summary>
internal static class Json
{
    private static readonly JsonSerializerOptions s_indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Indented(JsonNode node) => node.ToJsonString(s_indented);
}
