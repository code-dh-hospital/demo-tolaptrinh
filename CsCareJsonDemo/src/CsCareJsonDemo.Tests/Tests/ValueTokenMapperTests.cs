using System.Collections.Generic;
using CsCareJsonDemo.Domain.Models;
using CsCareJsonDemo.Domain.Services;
using Newtonsoft.Json.Linq;

namespace CsCareJsonDemo.Tests
{
    // Catalog giả lập cho ValueTokenMapper (không cần load file thật).
    internal sealed class FakeGiaTriCatalog : IGiaTriCatalog
    {
        private readonly Dictionary<string, List<GiaTriModel>> _map = new Dictionary<string, List<GiaTriModel>>();

        public void Add(string type, string maso, string diengiai)
        {
            if (!_map.ContainsKey(type)) _map[type] = new List<GiaTriModel>();
            _map[type].Add(new GiaTriModel { Type = type, Maso = maso, Diengiai = diengiai });
        }

        public IList<GiaTriModel> GetGiaTriTheoType(string type)
        {
            return _map.ContainsKey(type) ? _map[type] : new List<GiaTriModel>();
        }
    }

    // Kiểm thử map giá trị ô -> JToken theo kieunhap (SO/TEXT/MEMO/DM/TINH).
    public static class ValueTokenMapperTests
    {
        public static void Run(TestHarness h)
        {
            h.Section("ValueTokenMapper (o -> JToken)");

            var cat = new FakeGiaTriCatalog();
            cat.Add("DANIEM", "HONG", "Hồng");
            cat.Add("DANIEM", "NHOT", "Nhợt");
            cat.Add("CHEDOAN", "CHAO", "Cháo");
            cat.Add("CHEDOAN", "SUA", "Sữa");
            var m = new ValueTokenMapper(cat);

            h.Case("SO: '134' -> number 134", () =>
            {
                var ct = new ChiTieuModel { Maso = "VS_MACH", Kieunhap = "SO" };
                var tok = m.ToToken(ct, "134");
                TestHarness.NotNull(tok);
                TestHarness.Equal(JTokenType.Float, tok.Type == JTokenType.Integer ? JTokenType.Float : tok.Type);
                TestHarness.EqualNum(134, (double)tok);
            });

            h.Case("SO: '37.5' -> number 37.5", () =>
            {
                var ct = new ChiTieuModel { Maso = "VS_ND", Kieunhap = "SO" };
                var tok = m.ToToken(ct, "37.5");
                TestHarness.EqualNum(37.5, (double)tok);
            });

            h.Case("O rong -> null (EAV chi luu o co gia tri)", () =>
            {
                var ct = new ChiTieuModel { Maso = "X", Kieunhap = "TEXT" };
                TestHarness.Equal(null, m.ToToken(ct, ""));
                TestHarness.Equal(null, m.ToToken(ct, "   "));
                TestHarness.Equal(null, m.ToToken(ct, null));
            });

            h.Case("TEXT -> string giu nguyen", () =>
            {
                var ct = new ChiTieuModel { Maso = "ND", Kieunhap = "TEXT" };
                var tok = m.ToToken(ct, "be tinh moi hong");
                TestHarness.Equal("be tinh moi hong", (string)tok);
            });

            h.Case("TINH -> luon null (readonly)", () =>
            {
                var ct = new ChiTieuModel { Maso = "BMI", Kieunhap = "TINH" };
                TestHarness.Equal(null, m.ToToken(ct, "18.5"));
            });

            h.Case("DM single: dien giai 'Hồng' -> ma 'HONG'", () =>
            {
                var ct = new ChiTieuModel { Maso = "TT_DANIEM", Kieunhap = "DM", TypeDm = "DANIEM", ChonNhieu = false };
                var tok = m.ToToken(ct, "Hồng");
                TestHarness.Equal("HONG", (string)tok);
            });

            h.Case("DM single: ma 'HONG' giu nguyen", () =>
            {
                var ct = new ChiTieuModel { Maso = "TT_DANIEM", Kieunhap = "DM", TypeDm = "DANIEM", ChonNhieu = false };
                var tok = m.ToToken(ct, "HONG");
                TestHarness.Equal("HONG", (string)tok);
            });

            h.Case("DM multi: 'CHAO,SUA' -> array [CHAO, SUA]", () =>
            {
                var ct = new ChiTieuModel { Maso = "DD_CHEDOAN", Kieunhap = "DM", TypeDm = "CHEDOAN", ChonNhieu = true };
                var tok = m.ToToken(ct, "CHAO,SUA");
                TestHarness.True(tok.Type == JTokenType.Array);
                var arr = (JArray)tok;
                TestHarness.Equal(2, arr.Count);
                TestHarness.Equal("CHAO", (string)arr[0]);
                TestHarness.Equal("SUA", (string)arr[1]);
            });

            h.Case("DM multi: dien giai 'Cháo, Sữa' -> array ma", () =>
            {
                var ct = new ChiTieuModel { Maso = "DD_CHEDOAN", Kieunhap = "DM", TypeDm = "CHEDOAN", ChonNhieu = true };
                var tok = m.ToToken(ct, "Cháo, Sữa");
                var arr = (JArray)tok;
                TestHarness.Equal("CHAO", (string)arr[0]);
                TestHarness.Equal("SUA", (string)arr[1]);
            });

            h.Case("DM multi rong -> null", () =>
            {
                var ct = new ChiTieuModel { Maso = "DD_CHEDOAN", Kieunhap = "DM", TypeDm = "CHEDOAN", ChonNhieu = true };
                TestHarness.Equal(null, m.ToToken(ct, ","));
            });
        }
    }
}
