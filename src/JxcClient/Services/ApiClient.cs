using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace JxcClient.Services;

public class ApiClient
{
    private static HttpClient _http = null!;
    private static string? _token;
    private static readonly System.Text.Json.JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
    public static string? CurrentRole { get; set; }

    public ApiClient()
    {
        if (_http == null)
        {
            _http = new HttpClient { BaseAddress = new Uri("http://localhost:5090") };
        }
    }

    public void SetToken(string token)
    {
        _token = token;
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    private static void EnsureAuth()
    {
        if (_token != null && _http.DefaultRequestHeaders.Authorization == null)
        {
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _token);
        }
    }

    public async Task<T?> GetAsync<T>(string url)
    {
        EnsureAuth();
        var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(_jsonOptions);
    }

    public async Task<List<T>> GetListAsync<T>(string url)
    {
        return await GetAsync<List<T>>(url) ?? new List<T>();
    }

    public async Task<List<T>> GetPaginatedListAsync<T>(string url)
    {
        EnsureAuth();
        var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        var node = System.Text.Json.Nodes.JsonNode.Parse(json);
        var itemsArray = node?["items"]?.AsArray();
        if (itemsArray == null) return new();
        var result = new List<T>();
        foreach (var item in itemsArray)
        {
            var obj = System.Text.Json.JsonSerializer.Deserialize<T>(item, _jsonOptions);
            if (obj != null) result.Add(obj);
        }
        return result;
    }

    public async Task<T?> PostAsync<T>(string url, object data)
    {
        EnsureAuth();
        var response = await _http.PostAsJsonAsync(url, data);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"请求失败({(int)response.StatusCode}): {body}");
        }
        return await response.Content.ReadFromJsonAsync<T>(_jsonOptions);
    }

    public async Task PutAsync(string url, object data)
    {
        EnsureAuth();
        var response = await _http.PutAsJsonAsync(url, data);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"请求失败({(int)response.StatusCode}): {body}");
        }
    }

    public async Task DeleteAsync(string url)
    {
        EnsureAuth();
        var response = await _http.DeleteAsync(url);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"删除失败({(int)response.StatusCode}): {body}");
        }
    }

    public async Task<byte[]> GetByteArrayAsync(string url)
    {
        EnsureAuth();
        var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }

    public async Task<string> GetStringAsync(string url)
    {
        EnsureAuth();
        var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    public async Task<T?> PostFileAsync<T>(string url, string filePath, string fileParam = "file")
    {
        EnsureAuth();
        using var form = new MultipartFormDataContent();
        var fileBytes = await File.ReadAllBytesAsync(filePath);
        form.Add(new ByteArrayContent(fileBytes), fileParam, Path.GetFileName(filePath));
        var response = await _http.PostAsync(url, form);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync();
        return System.Text.Json.JsonSerializer.Deserialize<T>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    public async Task<byte[]> PostFileGetBytesAsync(string url, string filePath, string fileParam = "file")
    {
        EnsureAuth();
        using var form = new MultipartFormDataContent();
        var fileBytes = await File.ReadAllBytesAsync(filePath);
        form.Add(new ByteArrayContent(fileBytes), fileParam, Path.GetFileName(filePath));
        var response = await _http.PostAsync(url, form);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }
}
