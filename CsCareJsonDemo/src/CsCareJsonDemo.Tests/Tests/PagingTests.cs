using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Reports.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử phân tờ report: group theo ngày rồi chunk theo socot_in.
    public static class PagingTests
    {
        private static CsCotThoiDiemModel C(string ngay, string gio, int thutu)
        {
            return new CsCotThoiDiemModel { Ngay = ngay, Gio = gio, Thutu = (short)thutu };
        }

        public static void Run(TestHarness h)
        {
            h.Section("ReportPagingService (phan to)");

            var svc = new ReportPagingService();

            h.Case("1 ngay 4 cot, socot_in=4 -> 1 to", () =>
            {
                var p = new CsPhieuChamSocModel();
                p.Cot.Add(C("2026-03-31", "07:00", 1));
                p.Cot.Add(C("2026-03-31", "10:00", 2));
                p.Cot.Add(C("2026-03-31", "13:00", 3));
                p.Cot.Add(C("2026-03-31", "19:00", 4));
                var pages = svc.SplitByDayAndColumn(p, 4);
                TestHarness.Equal(1, pages.Count);
                TestHarness.Equal(4, pages[0].Cot.Count);
            });

            h.Case("1 ngay 9 cot, socot_in=4 -> 3 to (4+4+1)", () =>
            {
                var p = new CsPhieuChamSocModel();
                for (var i = 1; i <= 9; i++)
                {
                    p.Cot.Add(C("2026-03-31", string.Format("{0:00}:00", i), i));
                }
                var pages = svc.SplitByDayAndColumn(p, 4);
                TestHarness.Equal(3, pages.Count);
                TestHarness.Equal(4, pages[0].Cot.Count);
                TestHarness.Equal(4, pages[1].Cot.Count);
                TestHarness.Equal(1, pages[2].Cot.Count);
            });

            h.Case("2 ngay khac nhau -> to rieng theo ngay", () =>
            {
                var p = new CsPhieuChamSocModel();
                p.Cot.Add(C("2026-03-31", "07:00", 1));
                p.Cot.Add(C("2026-04-01", "07:00", 2));
                var pages = svc.SplitByDayAndColumn(p, 9);
                TestHarness.Equal(2, pages.Count, "Moi ngay 1 to rieng");
                TestHarness.True(pages[0].Ngay != pages[1].Ngay);
            });

            h.Case("Cap 1: 9 cot 1 ngay, socot_in=9 -> vua 1 to", () =>
            {
                var p = new CsPhieuChamSocModel();
                for (var i = 1; i <= 9; i++)
                {
                    p.Cot.Add(C("2026-03-31", string.Format("{0:00}:00", i), i));
                }
                var pages = svc.SplitByDayAndColumn(p, 9);
                TestHarness.Equal(1, pages.Count);
                TestHarness.Equal(9, pages[0].Cot.Count);
            });

            h.Case("Cot duoc sap theo gio trong to", () =>
            {
                var p = new CsPhieuChamSocModel();
                p.Cot.Add(C("2026-03-31", "19:00", 1));
                p.Cot.Add(C("2026-03-31", "07:00", 2));
                p.Cot.Add(C("2026-03-31", "13:00", 3));
                var pages = svc.SplitByDayAndColumn(p, 9);
                TestHarness.Equal("07:00", pages[0].Cot[0].Gio);
                TestHarness.Equal("13:00", pages[0].Cot[1].Gio);
                TestHarness.Equal("19:00", pages[0].Cot[2].Gio);
            });

            h.Case("socot_in <= 0 -> coi nhu 1", () =>
            {
                var p = new CsPhieuChamSocModel();
                p.Cot.Add(C("2026-03-31", "07:00", 1));
                p.Cot.Add(C("2026-03-31", "10:00", 2));
                var pages = svc.SplitByDayAndColumn(p, 0);
                TestHarness.Equal(2, pages.Count, "socot_in=0 -> moi cot 1 to");
            });

            h.Case("RuntimePageNumber tang lien tuc", () =>
            {
                var p = new CsPhieuChamSocModel();
                for (var i = 1; i <= 6; i++)
                {
                    p.Cot.Add(C("2026-03-31", string.Format("{0:00}:00", i), i));
                }
                var pages = svc.SplitByDayAndColumn(p, 4); // 4 + 2
                TestHarness.Equal(1, pages[0].RuntimePageNumber);
                TestHarness.Equal(2, pages[1].RuntimePageNumber);
            });
        }
    }
}
