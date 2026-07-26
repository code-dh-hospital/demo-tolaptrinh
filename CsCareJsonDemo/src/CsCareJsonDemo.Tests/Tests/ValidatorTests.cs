using System.Collections.Generic;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử P3 - validate phiếu khi lưu.
    public static class ValidatorTests
    {
        private static List<ChiTieuModel> ChiTieuMau()
        {
            return new List<ChiTieuModel>
            {
                new ChiTieuModel { Maso = "VS_MACH", Diengiai = "Mạch", Kieunhap = "SO", GtMin = 20, GtMax = 250 },
                new ChiTieuModel { Maso = "VS_SPO2", Diengiai = "SpO2", Kieunhap = "SO", GtMin = 0, GtMax = 100 },
                new ChiTieuModel { Maso = "ND_TONGQUAT", Diengiai = "Nhận định", Kieunhap = "TEXT" }
            };
        }

        private static CsCotThoiDiemModel Cot(string ngay, string gio, JObject giatri)
        {
            return new CsCotThoiDiemModel { Ngay = ngay, Gio = gio, Giatri = giatri ?? new JObject() };
        }

        public static void Run(TestHarness h)
        {
            h.Section("PhieuValidator (P3 - validate khi luu)");

            var v = new PhieuValidator();
            var ct = ChiTieuMau();

            h.Case("Phieu khong co cot -> loi NO_COLUMN", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                var loi = v.Validate(p, ct);
                TestHarness.True(loi.Any(x => x.Code == "NO_COLUMN"));
            });

            h.Case("Phieu hop le -> khong loi", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", JObject.FromObject(new { VS_MACH = 120, VS_SPO2 = 98 })));
                p.Cot.Add(Cot("2026-03-31", "10:00", JObject.FromObject(new { VS_MACH = 118 })));
                var loi = v.Validate(p, ct);
                TestHarness.Equal(0, loi.Count, "Phieu hop le van bao loi: " +
                    string.Join("; ", loi.Select(x => x.Message)));
            });

            h.Case("Trung ngay+gio -> loi DUP_TIME", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", null));
                p.Cot.Add(Cot("2026-03-31", "07:00", null));
                var loi = v.Validate(p, ct);
                TestHarness.True(loi.Any(x => x.Code == "DUP_TIME"), "Phai phat hien trung thoi diem");
            });

            h.Case("Khac gio cung ngay -> khong DUP_TIME", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", null));
                p.Cot.Add(Cot("2026-03-31", "08:00", null));
                var loi = v.Validate(p, ct);
                TestHarness.False(loi.Any(x => x.Code == "DUP_TIME"));
            });

            h.Case("SO vuot max -> loi MAX", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", JObject.FromObject(new { VS_SPO2 = 150 })));
                var loi = v.Validate(p, ct);
                TestHarness.True(loi.Any(x => x.Code == "MAX" && x.ChiTieu == "VS_SPO2"));
            });

            h.Case("SO duoi min -> loi MIN", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", JObject.FromObject(new { VS_MACH = 5 })));
                var loi = v.Validate(p, ct);
                TestHarness.True(loi.Any(x => x.Code == "MIN" && x.ChiTieu == "VS_MACH"));
            });

            h.Case("SO khong phai so -> loi BAD_NUMBER", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                var g = new JObject { ["VS_MACH"] = "abc" };
                p.Cot.Add(Cot("2026-03-31", "07:00", g));
                var loi = v.Validate(p, ct);
                TestHarness.True(loi.Any(x => x.Code == "BAD_NUMBER"));
            });

            h.Case("Bat buoc (requiredMaso) thieu -> loi REQUIRED", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", JObject.FromObject(new { VS_MACH = 120 })));
                var loi = v.Validate(p, ct, new[] { "VS_SPO2" });
                TestHarness.True(loi.Any(x => x.Code == "REQUIRED" && x.ChiTieu == "VS_SPO2"));
            });

            h.Case("Bat buoc du -> khong loi REQUIRED", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                p.Cot.Add(Cot("2026-03-31", "07:00", JObject.FromObject(new { VS_MACH = 120, VS_SPO2 = 98 })));
                var loi = v.Validate(p, ct, new[] { "VS_SPO2" });
                TestHarness.False(loi.Any(x => x.Code == "REQUIRED"));
            });

            h.Case("SO dang chuoi so hop le -> khong loi", () =>
            {
                var p = new CsPhieuChamSocModel { Maloai = "CS_C23" };
                var g = new JObject { ["VS_MACH"] = "120" };
                p.Cot.Add(Cot("2026-03-31", "07:00", g));
                var loi = v.Validate(p, ct);
                TestHarness.Equal(0, loi.Count);
            });
        }
    }
}
