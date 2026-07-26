using System;
using System.Globalization;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Domain.Services
{
    // Danh mục giá trị cần cho việc map mã <-> diễn giải.
    // Tách interface để logic thuần không phụ thuộc DemoDataContext (WinForms) và test được.
    public interface IGiaTriCatalog
    {
        // Trả về danh sách giá trị (mã + diễn giải) của 1 type danh mục.
        System.Collections.Generic.IList<GiaTriModel> GetGiaTriTheoType(string type);
    }

    // Logic THUẦN chuyển giá trị 1 ô (raw string/display) -> JToken theo kiểu nhập của chỉ tiêu.
    // Trước đây nằm trong GridPayloadMapper (dính DevExpress GridView). Tách ra để:
    //   - Dùng chung cho form (khi build payload) và test console.
    //   - Kiểm thử độc lập, không cần DevExpress.
    public sealed class ValueTokenMapper
    {
        private readonly IGiaTriCatalog _catalog;

        public ValueTokenMapper(IGiaTriCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException("catalog");
            }
            _catalog = catalog;
        }

        // Chuyển giá trị cell -> JToken theo kiểu nhập; ô rỗng trả null (EAV chỉ lưu ô có giá trị).
        public JToken ToToken(ChiTieuModel ct, object raw)
        {
            if (ct == null || raw == null)
            {
                return null;
            }
            var s = Convert.ToString(raw);
            if (string.IsNullOrEmpty(s) || s.Trim().Length == 0)
            {
                return null;
            }

            switch (ct.Kieunhap)
            {
                case "SO":
                    double num;
                    if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out num) ||
                        double.TryParse(s, NumberStyles.Any, CultureInfo.CurrentCulture, out num))
                    {
                        return new JValue(num);
                    }
                    return new JValue(s);

                case "DM":
                    if (ct.ChonNhieu)
                    {
                        // "CHAO,SUA" hoặc "Cháo, Sữa" -> array mã.
                        var parts = s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                     .Select(p => p.Trim())
                                     .Where(p => p.Length > 0)
                                     .Select(p => ToMa(ct.TypeDm, p))
                                     .ToArray();
                        return parts.Length == 0 ? null : new JArray(parts);
                    }
                    return new JValue(ToMa(ct.TypeDm, s.Trim()));

                case "TINH":
                    // Chỉ tiêu tính toán không lưu từ ô nhập (readonly).
                    return null;

                default: // TEXT | MEMO
                    return new JValue(s);
            }
        }

        // Nếu người dùng chọn hiển thị diễn giải, chuyển ngược về mã. Nếu đã là mã thì giữ nguyên.
        public string ToMa(string type, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }
            var list = _catalog.GetGiaTriTheoType(type);
            var byMa = list.FirstOrDefault(x => x.Maso == value);
            if (byMa != null)
            {
                return byMa.Maso;
            }
            var byTen = list.FirstOrDefault(x =>
                string.Equals(x.Diengiai, value, StringComparison.OrdinalIgnoreCase));
            return byTen != null ? byTen.Maso : value;
        }
    }
}
