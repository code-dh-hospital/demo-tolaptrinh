using System.Collections.Generic;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Reports.Services
{
    // Tách phần "resolve mã -> diễn giải" thành interface để Reports không phụ thuộc WinForms.
    public interface ICatalogResolver
    {
        string RenderGiaTri(string type, string ma);
        string RenderMaHoa(string nhom, string ma);
        ChiTieuModel FindChiTieu(string maso);
        // Tên nhóm hiển thị (ghép cha/con nếu là nhóm con).
        string TenNhom(string manhom);
        // Tên nhân viên hiển thị theo manv.
        string TenNhanVien(string manv);
    }

    // Render giá trị 1 ô và khối mã hóa cho report.
    public sealed class ReportValueRenderer
    {
        private readonly ICatalogResolver _resolver;

        public ReportValueRenderer(ICatalogResolver resolver)
        {
            _resolver = resolver;
        }

        // Giá trị 1 ô theo chỉ tiêu: DM -> diễn giải; MULTILIST -> nối ", "; số/text giữ nguyên.
        public string RenderCell(ChiTieuModel ct, JObject giatri)
        {
            if (ct == null || giatri == null)
            {
                return string.Empty;
            }
            var tok = giatri[ct.Maso];
            if (tok == null || tok.Type == JTokenType.Null)
            {
                return string.Empty;
            }

            if (ct.Kieunhap == "DM")
            {
                if (ct.ChonNhieu && tok.Type == JTokenType.Array)
                {
                    return string.Join(", ", ((JArray)tok).Select(x => _resolver.RenderGiaTri(ct.TypeDm, (string)x)));
                }
                return _resolver.RenderGiaTri(ct.TypeDm, (string)tok);
            }
            return tok.ToString();
        }

        // Khối "Nội dung mã hóa" tự sinh: gom mọi mã đã dùng trong các cột.
        // Kết quả ví dụ: "T: 1=Thực hiện y lệnh thuốc uống; C: C2=Đo dấu hiệu sinh tồn, ..."
        public string RenderNoiDungMaHoa(IEnumerable<CsCotThoiDiemModel> cot)
        {
            var used = new Dictionary<string, HashSet<string>>();
            foreach (var c in cot)
            {
                if (c.Mahoa == null)
                {
                    continue;
                }
                foreach (var prop in c.Mahoa.Properties())
                {
                    var nhom = prop.Name;
                    if (!used.ContainsKey(nhom))
                    {
                        used[nhom] = new HashSet<string>();
                    }
                    if (prop.Value.Type == JTokenType.Array)
                    {
                        foreach (var v in (JArray)prop.Value)
                        {
                            used[nhom].Add((string)v);
                        }
                    }
                }
            }

            var lines = new List<string>();
            foreach (var kv in used)
            {
                var items = kv.Value
                    .OrderBy(x => x)
                    .Select(ma => ma + "=" + _resolver.RenderMaHoa(kv.Key, ma));
                lines.Add(kv.Key + ": " + string.Join(", ", items));
            }
            return string.Join("\n", lines);
        }

        // Mã hóa của 1 cột dạng "T:1 | C:C2,C3 | TV:4,10"
        public string RenderMaHoaCot(CsCotThoiDiemModel cot)
        {
            if (cot.Mahoa == null)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            foreach (var prop in cot.Mahoa.Properties())
            {
                if (prop.Value.Type == JTokenType.Array)
                {
                    var codes = ((JArray)prop.Value).Select(x => (string)x);
                    parts.Add(prop.Name + ":" + string.Join(",", codes));
                }
            }
            return string.Join(" | ", parts);
        }
    }
}
