using System.Collections.Generic;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Reports.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử render giá trị ô + khối "Nội dung mã hóa" của report.
    // Dùng DemoDataContext thật (đã load danh mục) làm ICatalogResolver để render dữ liệu thực.
    public static class RendererTests
    {
        public static void Run(TestHarness h)
        {
            h.Section("ReportValueRenderer (render report)");

            var ctx = CatalogTests.LoadContext();
            var r = new ReportValueRenderer(ctx);

            h.Case("RenderCell DM single -> dien giai", () =>
            {
                var ct = new ChiTieuModel { Maso = "TT_DANIEM", Kieunhap = "DM", TypeDm = "DANIEM" };
                var g = new JObject { ["TT_DANIEM"] = "HONG" };
                TestHarness.Equal("Hồng", r.RenderCell(ct, g));
            });

            h.Case("RenderCell DM multi -> noi bang ', '", () =>
            {
                var ct = new ChiTieuModel { Maso = "DD_CHEDOAN", Kieunhap = "DM", TypeDm = "CHEDOAN", ChonNhieu = true };
                var g = new JObject { ["DD_CHEDOAN"] = new JArray("CHAO", "SUA") };
                TestHarness.Equal("Cháo, Sữa", r.RenderCell(ct, g));
            });

            h.Case("RenderCell SO -> giu nguyen so", () =>
            {
                var ct = new ChiTieuModel { Maso = "VS_MACH", Kieunhap = "SO" };
                var g = new JObject { ["VS_MACH"] = 134 };
                TestHarness.Equal("134", r.RenderCell(ct, g));
            });

            h.Case("RenderCell o rong -> chuoi rong", () =>
            {
                var ct = new ChiTieuModel { Maso = "X", Kieunhap = "TEXT" };
                TestHarness.Equal("", r.RenderCell(ct, new JObject()));
            });

            h.Case("RenderNoiDungMaHoa gom ma tu nhieu cot", () =>
            {
                var cot = new List<CsCotThoiDiemModel>
                {
                    new CsCotThoiDiemModel { Mahoa = new JObject { ["T"] = new JArray("1"), ["C"] = new JArray("C2", "C3") } },
                    new CsCotThoiDiemModel { Mahoa = new JObject { ["T"] = new JArray("1"), ["TV"] = new JArray("4") } }
                };
                var s = r.RenderNoiDungMaHoa(cot);
                TestHarness.NotNull(s);
                // Phai chua nhom T, C, TV va khong lap ma T:1.
                TestHarness.True(s.Contains("T:") || s.Contains("T "), "Thieu nhom T");
                TestHarness.True(s.Contains("C2"), "Thieu ma C2");
                TestHarness.True(s.Contains("4"), "Thieu ma TV 4");
            });

            h.Case("RenderNoiDungMaHoa cot rong -> khong loi", () =>
            {
                var s = r.RenderNoiDungMaHoa(new List<CsCotThoiDiemModel>
                {
                    new CsCotThoiDiemModel { Mahoa = null }
                });
                TestHarness.Equal("", s);
            });

            h.Case("RenderMaHoaCot 1 cot -> 'T:1 | C:C2,C3'", () =>
            {
                var cot = new CsCotThoiDiemModel { Mahoa = new JObject { ["T"] = new JArray("1"), ["C"] = new JArray("C2", "C3") } };
                var s = r.RenderMaHoaCot(cot);
                TestHarness.True(s.Contains("T:1"), "Thieu T:1");
                TestHarness.True(s.Contains("C:C2,C3"), "Thieu C:C2,C3");
            });
        }
    }
}
