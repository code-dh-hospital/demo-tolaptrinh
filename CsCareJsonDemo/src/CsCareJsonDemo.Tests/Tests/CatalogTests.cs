using System.Linq;
using CsCareJsonDemo.WinForms.Services;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử nạp danh mục + truy vấn metadata (DemoDataContext) — trái tim của kiến trúc metadata-driven.
    public static class CatalogTests
    {
        public static DemoDataContext LoadContext()
        {
            var jsonc = new JsoncFileService();
            var ctx = new DemoDataContext(jsonc);
            ctx.LoadAll(Program.TablesFolder);
            return ctx;
        }

        public static void Run(TestHarness h)
        {
            h.Section("Danh muc (DemoDataContext)");

            var ctx = LoadContext();

            h.Case("Nap day du 4 bang danh muc + 3 bang nen", () =>
            {
                TestHarness.True(ctx.Nhom.Count > 0, "cs_dm_nhom rong");
                TestHarness.True(ctx.ChiTieu.Count > 0, "cs_dm_chitieu rong");
                TestHarness.True(ctx.GiaTri.Count > 0, "cs_dm_giatri rong");
                TestHarness.True(ctx.MaHoa.Count > 0, "cs_dm_mahoa rong");
                TestHarness.True(ctx.BenhNhan.Count > 0, "dmbenhnhan rong");
                TestHarness.True(ctx.NhanVien.Count > 0, "dmnhanvien rong");
                TestHarness.True(ctx.QtDieuTri.Count > 0, "qtdieutri rong");
            });

            h.Case("GetLoaiPhieu CS_C1 -> layout C1, socot_in 9", () =>
            {
                var lp = ctx.GetLoaiPhieu("CS_C1");
                TestHarness.Equal("C1", lp.Layout);
                TestHarness.Equal(9, lp.SocotIn);
            });

            h.Case("GetLoaiPhieu CS_C23 -> layout C23, socot_in 4", () =>
            {
                var lp = ctx.GetLoaiPhieu("CS_C23");
                TestHarness.Equal("C23", lp.Layout);
                TestHarness.Equal(4, lp.SocotIn);
            });

            h.Case("GetChiTieuApDung CS_C1 sap dung thu tu apdung", () =>
            {
                var ds = ctx.GetChiTieuApDung("CS_C1");
                TestHarness.True(ds.Count > 0, "Khong co chi tieu nao cho CS_C1");
                // Kiem tra da sap tang theo apdung[maloai].
                for (var i = 1; i < ds.Count; i++)
                {
                    TestHarness.True(
                        ds[i - 1].Apdung["CS_C1"] <= ds[i].Apdung["CS_C1"],
                        "Thu tu apdung CS_C1 khong tang dan");
                }
            });

            h.Case("GetChiTieuApDung chi lay chi tieu co apdung chua maloai", () =>
            {
                var ds = ctx.GetChiTieuApDung("CS_C23");
                TestHarness.True(ds.All(c => c.Apdung.ContainsKey("CS_C23")),
                    "Co chi tieu khong ap dung CS_C23 bi lot vao");
            });

            h.Case("RenderGiaTri: ma -> dien giai", () =>
            {
                // DANIEM/HONG -> "Hồng" (theo cs_dm_giatri).
                var s = ctx.RenderGiaTri("DANIEM", "HONG");
                TestHarness.Equal("Hồng", s);
            });

            h.Case("RenderGiaTri: ma khong ton tai -> tra lai chinh ma", () =>
            {
                TestHarness.Equal("XYZ", ctx.RenderGiaTri("DANIEM", "XYZ"));
            });

            h.Case("RenderMaHoa: nhom+ma -> dien giai (khac ma goc)", () =>
            {
                // T:1 phai co trong cs_dm_mahoa.
                var s = ctx.RenderMaHoa("T", "1");
                TestHarness.NotNull(s);
                TestHarness.True(s != "1", "T:1 chua duoc seed dien giai");
            });

            h.Case("GetTenNhomDayDu ghep cha/con neu la nhom con", () =>
            {
                // Tim 1 nhom co maso_cha de kiem chung.
                var con = ctx.Nhom.FirstOrDefault(n => !string.IsNullOrEmpty(n.MasoCha));
                if (con != null)
                {
                    var ten = ctx.GetTenNhomDayDu(con.Maso);
                    TestHarness.True(ten.Contains("/"), "Nhom con phai hien thi dang 'Cha / Con'");
                }
            });

            h.Case("GetGiaTriTheoType tra dung so luong theo type", () =>
            {
                var pccs = ctx.GetGiaTriTheoType("PCCS");
                TestHarness.True(pccs.Count >= 3, "PCCS phai co it nhat 3 gia tri (Cap I/II/III)");
                TestHarness.True(pccs.All(x => x.Type == "PCCS"));
            });
        }
    }
}
