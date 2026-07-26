using System;
using System.IO;
using System.Text;
using CsCareJsonDemo.Domain.Json;
using Newtonsoft.Json;

namespace CsCareJsonDemo.WinForms.Services
{
    // Loader JSONC bắt buộc (spec §5): bỏ comment trước khi deserialize.
    public sealed class JsoncFileService
    {
        public T Read<T>(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Không tìm thấy file JSONC", path);
            }

            var text = File.ReadAllText(path, Encoding.UTF8);
            var json = JsoncDocument.StripComments(text);
            return JsonConvert.DeserializeObject<T>(json);
        }

        // Parse trực tiếp từ chuỗi (dùng cho unit test).
        public T ReadFromString<T>(string text)
        {
            var json = JsoncDocument.StripComments(text);
            return JsonConvert.DeserializeObject<T>(json);
        }

        // File output lưu JSON chuẩn (không comment) để report đọc chắc chắn.
        public void WriteJson<T>(string path, T value)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var json = JsonConvert.SerializeObject(value, Formatting.Indented);
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }
    }
}
