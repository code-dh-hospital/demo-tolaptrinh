using System.IO;
using System.Linq;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.WinForms.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử round-trip: JSONC -> model -> ghi JSON -> đọc lại -> so khớp.
    // Chứng minh "1 JSONB vào/ra" bảo toàn dữ liệu qua file.
    public static class RoundTripTests
    {
        public static void Run(TestHarness h)
        {
            h.Section("Round-trip luu/mo phieu");

            var jsonc = new JsoncFileService();
            var outFolder = Path.Combine(Path.GetTempPath(), "cscare_test_out");
            var phieuFile = new PhieuFileService(jsonc, outFolder);

            var samplePath = Path.Combine(Program.PhieuFolder, "cs_phieuchamsoc_1001.jsonc");

            h.Case("Mo phieu mau 1001 OK", () =>
            {
                var p = phieuFile.Open(samplePath);
                TestHarness.NotNull(p);
                TestHarness.Equal("CS_C23", p.Maloai);
                TestHarness.Equal(4, p.Cot.Count);
                TestHarness.True(p.Cot[0].Giatri.Count > 0, "Cot 1 phai co giatri");
            });

            h.Case("Save roi Open lai -> so cot & giatri giu nguyen", () =>
            {
                var p = phieuFile.Open(samplePath);
                var savedPath = phieuFile.SaveAs(p);
                TestHarness.True(File.Exists(savedPath), "File output khong duoc tao");

                var p2 = phieuFile.Open(savedPath);
                TestHarness.Equal(p.Cot.Count, p2.Cot.Count);
                TestHarness.Equal(p.Idchamsoc, p2.Idchamsoc);
                TestHarness.Equal(p.Maloai, p2.Maloai);

                // So khop giatri tung cot bang JSON.
                for (var i = 0; i < p.Cot.Count; i++)
                {
                    TestHarness.True(
                        JToken.DeepEquals(p.Cot[i].Giatri, p2.Cot[i].Giatri),
                        "Giatri cot " + (i + 1) + " sai lech sau round-trip");
                    TestHarness.True(
                        JToken.DeepEquals(p.Cot[i].Mahoa, p2.Cot[i].Mahoa),
                        "Mahoa cot " + (i + 1) + " sai lech sau round-trip");
                }
            });

            h.Case("Mahoa duoc bao toan (T/C/TV)", () =>
            {
                var p = phieuFile.Open(samplePath);
                var m0 = p.Cot[0].Mahoa;
                TestHarness.NotNull(m0["T"]);
                TestHarness.Equal("1", (string)((JArray)m0["T"])[0]);
                TestHarness.True(((JArray)m0["C"]).Count == 2, "C phai co 2 ma");
            });

            h.Case("Chedoan (multi-select) doc dung mang", () =>
            {
                var p = phieuFile.Open(samplePath);
                var che = p.Cot[0].Giatri["DD_CHEDOAN"];
                TestHarness.NotNull(che);
                TestHarness.True(che.Type == JTokenType.Array, "DD_CHEDOAN phai la mang");
                var arr = ((JArray)che).Select(x => (string)x).ToList();
                TestHarness.True(arr.Contains("CHAO") && arr.Contains("SUA"),
                    "DD_CHEDOAN phai chua CHAO va SUA");
            });

            h.Case("Header hanhchinh giu nguyen sau round-trip", () =>
            {
                var p = phieuFile.Open(samplePath);
                var savedPath = phieuFile.SaveAs(p);
                var p2 = phieuFile.Open(savedPath);
                TestHarness.Equal((string)p.Hanhchinh["tenbn"], (string)p2.Hanhchinh["tenbn"]);
                TestHarness.True(JToken.DeepEquals(p.Hanhchinh, p2.Hanhchinh),
                    "Khoi hanhchinh sai lech");
            });
        }
    }
}
