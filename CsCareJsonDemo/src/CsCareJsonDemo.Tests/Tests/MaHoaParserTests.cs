using System.Collections.Generic;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử P2 - parse/serialize mã can thiệp (nguồn cho khối "Nội dung mã hóa").
    public static class MaHoaParserTests
    {
        public static void Run(TestHarness h)
        {
            h.Section("MaHoaParser (P2 - ma can thiep)");

            var p = new MaHoaParser();

            h.Case("Parse 'T:1,6 | C:C2,C3 | TV:4,10'", () =>
            {
                var o = p.Parse("T:1,6 | C:C2,C3 | TV:4,10");
                TestHarness.Equal(3, o.Properties().Count());
                var t = (JArray)o["T"];
                TestHarness.Equal(2, t.Count);
                TestHarness.Equal("1", (string)t[0]);
                TestHarness.Equal("6", (string)t[1]);
                TestHarness.Equal(2, ((JArray)o["C"]).Count);
                TestHarness.Equal("10", (string)((JArray)o["TV"])[1]);
            });

            h.Case("Parse chap nhan dau ';' va khoang trang", () =>
            {
                var o = p.Parse(" t: 1 , 6 ;  c : C2 ");
                // nhom viet thuong -> chuyen hoa.
                TestHarness.NotNull(o["T"]);
                TestHarness.NotNull(o["C"]);
                TestHarness.Equal("1", (string)((JArray)o["T"])[0]);
            });

            h.Case("Parse loai trung ma trong 1 nhom", () =>
            {
                var o = p.Parse("T:1,1,1");
                TestHarness.Equal(1, ((JArray)o["T"]).Count);
            });

            h.Case("Parse gop nhom xuat hien nhieu lan", () =>
            {
                var o = p.Parse("T:1 | T:6");
                TestHarness.Equal(2, ((JArray)o["T"]).Count);
            });

            h.Case("Parse chuoi rong -> JObject rong", () =>
            {
                TestHarness.Equal(0, p.Parse("").Properties().Count());
                TestHarness.Equal(0, p.Parse(null).Properties().Count());
                TestHarness.Equal(0, p.Parse("   ").Properties().Count());
            });

            h.Case("Parse bo qua nhom khong co dau ':'", () =>
            {
                var o = p.Parse("abc | T:1");
                TestHarness.Equal(1, o.Properties().Count());
                TestHarness.NotNull(o["T"]);
            });

            h.Case("ToText round-trip Parse", () =>
            {
                var o = p.Parse("T:1,6 | C:C2,C3");
                var text = p.ToText(o);
                var o2 = p.Parse(text);
                TestHarness.True(JToken.DeepEquals(o, o2), "Parse->ToText->Parse phai bat bien");
            });

            h.Case("FindUnknownCodes phat hien ma sai", () =>
            {
                var catalog = new List<MaHoaModel>
                {
                    new MaHoaModel { Nhom = "T", Maso = "1", Diengiai = "Thuoc uong", Xoa = 0 },
                    new MaHoaModel { Nhom = "C", Maso = "C2", Diengiai = "Dau hieu sinh ton", Xoa = 0 }
                };
                var o = p.Parse("T:1,99 | C:C2");
                var unknown = p.FindUnknownCodes(o, catalog);
                TestHarness.Equal(1, unknown.Count);
                TestHarness.Equal("T:99", unknown[0]);
            });

            h.Case("FindUnknownCodes rong khi tat ca hop le", () =>
            {
                var catalog = new List<MaHoaModel>
                {
                    new MaHoaModel { Nhom = "T", Maso = "1", Xoa = 0 }
                };
                var unknown = p.FindUnknownCodes(p.Parse("T:1"), catalog);
                TestHarness.Equal(0, unknown.Count);
            });
        }
    }
}
