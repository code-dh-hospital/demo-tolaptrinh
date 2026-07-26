using System;
using System.Collections.Generic;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Domain.Services
{
    // P2 - Nhập mã can thiệp (T/XN/CLS/C/TV) cho 1 cột thời điểm.
    // Cho phép nhập/hiển thị dạng chuỗi gọn "T:1,6; C:C2,C3; TV:4,10" và
    // chuyển qua lại với cot.mahoa (JObject { "T":["1","6"], "C":["C2","C3"], ... }).
    // Đây là logic THUẦN (không DevExpress) để form + test dùng chung.
    public sealed class MaHoaParser
    {
        // Các nhóm mã can thiệp hợp lệ (khớp cs_dm_mahoa.nhom).
        public static readonly string[] KnownNhom = { "T", "XN", "CLS", "C", "TV" };

        // Parse chuỗi "T:1,6; C:C2,C3" -> JObject.
        // Chấp nhận phân tách nhóm bằng ';' hoặc '|'; mã trong nhóm bằng ','.
        // Bỏ qua nhóm rỗng, trim khoảng trắng, loại trùng, giữ thứ tự xuất hiện.
        public JObject Parse(string text)
        {
            var result = new JObject();
            if (string.IsNullOrWhiteSpace(text))
            {
                return result;
            }

            var groups = text.Split(new[] { ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var g in groups)
            {
                var idx = g.IndexOf(':');
                if (idx <= 0)
                {
                    continue;
                }
                var nhom = g.Substring(0, idx).Trim().ToUpperInvariant();
                if (nhom.Length == 0)
                {
                    continue;
                }
                var codesPart = g.Substring(idx + 1);
                var codes = codesPart
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(c => c.Trim())
                    .Where(c => c.Length > 0)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                if (codes.Count == 0)
                {
                    continue;
                }
                // Nếu nhóm xuất hiện nhiều lần -> gộp.
                JArray arr = result[nhom] as JArray;
                if (arr == null)
                {
                    arr = new JArray();
                    result[nhom] = arr;
                }
                foreach (var c in codes)
                {
                    if (!arr.Any(x => (string)x == c))
                    {
                        arr.Add(c);
                    }
                }
            }
            return result;
        }

        // Serialize mahoa JObject -> chuỗi gọn "T:1,6 | C:C2,C3" (dùng để hiển thị / nhập lại).
        public string ToText(JObject mahoa)
        {
            if (mahoa == null)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            foreach (var prop in mahoa.Properties())
            {
                if (prop.Value.Type != JTokenType.Array)
                {
                    continue;
                }
                var codes = ((JArray)prop.Value).Select(x => (string)x).Where(x => !string.IsNullOrEmpty(x));
                var joined = string.Join(",", codes);
                if (joined.Length > 0)
                {
                    parts.Add(prop.Name + ":" + joined);
                }
            }
            return string.Join(" | ", parts);
        }

        // Kiểm tra mọi mã trong chuỗi nhập có tồn tại trong danh mục mahoa không.
        // Trả về danh sách mã sai (rỗng = hợp lệ). catalog: (nhom, maso) đã seed.
        public IList<string> FindUnknownCodes(JObject mahoa, IEnumerable<MaHoaModel> catalog)
        {
            var unknown = new List<string>();
            if (mahoa == null)
            {
                return unknown;
            }
            var valid = new HashSet<string>(
                (catalog ?? Enumerable.Empty<MaHoaModel>())
                    .Where(m => m.Xoa == 0)
                    .Select(m => m.Nhom + ":" + m.Maso),
                StringComparer.Ordinal);

            foreach (var prop in mahoa.Properties())
            {
                if (prop.Value.Type != JTokenType.Array)
                {
                    continue;
                }
                foreach (var v in (JArray)prop.Value)
                {
                    var key = prop.Name + ":" + (string)v;
                    if (!valid.Contains(key))
                    {
                        unknown.Add(key);
                    }
                }
            }
            return unknown;
        }
    }
}
