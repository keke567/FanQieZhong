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

        public static T Load<T>(string fileName) where T : new()
        {
            try
            {
                string path = Path.Combine(DataDirectory, fileName);
                if (!File.Exists(path)) return new T();

                string json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? new T();
            }
            catch
            {
                return new T();
            }
        }

        public static void Save<T>(string fileName, T data)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                File.WriteAllText(Path.Combine(DataDirectory, fileName),
                    JsonSerializer.Serialize(data, JsonOptions));
            }
            catch
            {
                // 本地存储失败不影响主流程
            }
        }
    }
}
