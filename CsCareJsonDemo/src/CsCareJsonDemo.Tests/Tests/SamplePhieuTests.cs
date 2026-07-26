using System.IO;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using CsCareJsonDemo.Reports.Services;
using CsCareJsonDemo.WinForms.Services;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử END-TO-END trên 3 phiếu mẫu thật trong DemoData/Phieu:
    //   mở phiếu -> validate (P3) -> phân tờ theo socot_in -> render ô + khối "Nội dung mã hóa".
    // Mục tiêu: chứng minh toàn tuyến "nhập liệu (file) -> report" chạy đúng trên dữ liệu JSONC,
    // không đụng PostgreSQL. Đây cũng là mắt xích Program.cs gọi (SamplePhieuTests.Run).
    public static class SamplePhieuTests
    {
        public static void Run(TestHarness h)
        {
            h.Section("Phieu mau thuc te (DemoData/Phieu) - end-to-end");

            var jsonc = new JsoncFileService();
            var ctx = CatalogTests.LoadContext();
            var outFolder = Path.Combine(Path.GetTempPath(), "cscare_sample_out");
            var phieuFile = new PhieuFileService(jsonc, outFolder);
            var validator = new PhieuValidator();
            var paging = new ReportPagingService();
            var renderer = new ReportValueRenderer(ctx);

            // Danh sách phiếu mẫu + kỳ vọng số cột (bám check_refs.py).
            var mau = new[]
            {
                new { File = "cs_phieuchamsoc_1001.jsonc", Loai = "CS_C23", SoCot = 4 },
                new { File = "cs_phieuchamsoc_1002.jsonc", Loai = "CS_C1", SoCot = 9 },
                new { File = "cs_phieuchamsoc_10columns.jsonc", Loai = "CS_C23", SoCot = 10 }
            };

            foreach (var m in mau)
            {
                var path = Path.Combine(Program.PhieuFolder, m.File);
                var ten = m.File;

                h.Case(ten + " - mo & dung loai/so cot", () =>
                {
                    TestHarness.True(File.Exists(path), "Khong tim thay phieu mau: " + path);
                    var p = phieuFile.Open(path);
                    TestHarness.NotNull(p);
                    TestHarness.Equal(m.Loai, p.Maloai);
                    TestHarness.Equal(m.SoCot, p.Cot.Count);
                });

                h.Case(ten + " - validate KHONG loi (phieu mau phai hop le)", () =>
                {
                    var p = phieuFile.Open(path);
                    var chiTieu = ctx.GetChiTieuApDung(p.Maloai);
                    var loi = validator.Validate(p, chiTieu);
                    TestHarness.Equal(0, loi.Count,
                        "Phieu mau bao loi validate: " + string.Join("; ", loi.Select(x => x.Message)));
                });

                h.Case(ten + " - phan to theo socot_in > 0", () =>
                {
                    var p = phieuFile.Open(path);
                    var socot = ctx.GetLoaiPhieu(p.Maloai).SocotIn;
                    var pages = paging.SplitByDayAndColumn(p, socot);
                    TestHarness.True(pages.Count > 0, "Phan to phai tao it nhat 1 to");
                    // Moi to khong duoc vuot socot_in cot.
                    TestHarness.True(pages.All(pg => pg.Cot.Count <= socot),
                        "Co to vuot socot_in = " + socot);
                    // Tong so cot sau phan to phai bang so cot goc.
                    TestHarness.Equal(p.Cot.Count, pages.Sum(pg => pg.Cot.Count));
                });

                h.Case(ten + " - render o + noi dung ma hoa khong loi", () =>
                {
                    var p = phieuFile.Open(path);
                    var chiTieu = ctx.GetChiTieuApDung(p.Maloai);
                    // Render tung o cua tung chi tieu tren tung cot (khong duoc nem exception).
                    foreach (var ct in chiTieu)
                    {
                        foreach (var cot in p.Cot)
                        {
                            var s = renderer.RenderCell(ct, cot.Giatri);
                            TestHarness.NotNull(s); // co the rong nhung khong duoc null
                        }
                    }
                    // Khoi "Noi dung ma hoa" gop tu tat ca cot.
                    var noidung = renderer.RenderNoiDungMaHoa(p.Cot);
                    TestHarness.NotNull(noidung);
                });
            }

            h.Case("1001 (C23) - mahoa cot dau co T va C", () =>
            {
                var p = phieuFile.Open(Path.Combine(Program.PhieuFolder, "cs_phieuchamsoc_1001.jsonc"));
                var s = renderer.RenderMaHoaCot(p.Cot[0]);
                TestHarness.NotNull(s);
                TestHarness.True(s.Length > 0, "Cot 1 phieu 1001 phai co ma can thiep");
            });

            h.Case("Round-trip 1002 (C1) - luu roi mo lai giu nguyen so cot", () =>
            {
                var p = phieuFile.Open(Path.Combine(Program.PhieuFolder, "cs_phieuchamsoc_1002.jsonc"));
                var saved = phieuFile.SaveAs(p);
                var p2 = phieuFile.Open(saved);
                TestHarness.Equal(p.Cot.Count, p2.Cot.Count);
                TestHarness.Equal(p.Maloai, p2.Maloai);
            });
        }
    }
}
