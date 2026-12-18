using System.IO;
using System.Text.Json;

namespace FanQieZhong
{
    /// <summary>本地 JSON 数据存储（%LocalAppData%\FanQieZhong）</summary>
    public static class AppStorage
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public static string DataDirectory { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FanQieZhong");

        public static event Action<string>? StorageError;
        private static readonly HashSet<string> UnreadableFiles = new();

        public static T Load<T>(string fileName) where T : new()
        {
            try
            {
                string path = Path.Combine(DataDirectory, fileName);
                if (!File.Exists(path)) return new T();

                string json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? new T();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                // 读取失败时禁止用默认值覆盖用户原来的数据。
                UnreadableFiles.Add(fileName);
                StorageError?.Invoke($"无法读取 {fileName}，已保留原文件");
                return new T();
            }
        }

        public static bool Save<T>(string fileName, T data)
        {
            if (UnreadableFiles.Contains(fileName)) return false;
            string path = Path.Combine(DataDirectory, fileName);
            string tempPath = path + "." + Environment.ProcessId + ".tmp";
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(tempPath, JsonSerializer.Serialize(data, JsonOptions));
                File.Move(tempPath, path, overwrite: true);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                StorageError?.Invoke($"无法保存 {fileName}，请检查磁盘空间和写入权限");
                return false;
            }
        }
    }
}
