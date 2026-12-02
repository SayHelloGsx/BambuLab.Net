using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace BambuLab.Sdk.Json;

public class DefaultJsonSerializer : IJsonSerializer
{
    private static readonly ConcurrentDictionary<(bool CamelCase, bool Indented), JsonSerializerOptions> OptionsCache = new();

    public async Task<T?> DeserializeAsync<T>(string json, bool camelCase = true)
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return await JsonSerializer.DeserializeAsync<T>(stream, GetOptions(camelCase, false));
    }

    public T? Deserialize<T>(string json, bool camelCase = true)
    {
        return JsonSerializer.Deserialize<T>(json, GetOptions(camelCase, false));
    }

    public async Task<string> SerializeAsync<T>(T data, bool camelCase = true, bool indented = false)
    {
        await using var stream = new MemoryStream();
        await JsonSerializer.SerializeAsync(stream, data, GetOptions(camelCase, indented));
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public string Serialize<T>(T data, bool camelCase = true, bool indented = false)
    {
        return JsonSerializer.Serialize(data, GetOptions(camelCase, indented));
    }

    protected virtual JsonSerializerOptions GetOptions(bool camelCase, bool indented)
    {
        return OptionsCache.GetOrAdd((camelCase, indented), static key =>
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                WriteIndented = key.Indented
            };

            if (key.CamelCase)
            {
                options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            }

            return options;
        });
    }
}
