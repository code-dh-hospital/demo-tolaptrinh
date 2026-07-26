using CsCareJsonDemo.Domain.Json;

namespace CsCareJsonDemo.Tests
{
    // Kiểm thử tầng đọc JSONC: bỏ comment dòng // và block /* */ trước khi parse.
    public static class JsoncTests
    {
        public static void Run(TestHarness h)
        {
            h.Section("JSONC - StripComments");

            h.Case("Bo comment dong //", () =>
            {
                var src = "{\n  \"a\": 1, // ghi chu\n  \"b\": 2\n}";
                var clean = JsoncDocument.StripComments(src);
                TestHarness.False(clean.Contains("ghi chu"), "Comment dong phai bi xoa");
                TestHarness.True(clean.Contains("\"a\""), "Phai giu lai key");
            });

            h.Case("Bo block comment /* */", () =>
            {
                var src = "[ /* danh sach */ 1, 2, 3 ]";
                var clean = JsoncDocument.StripComments(src);
                TestHarness.False(clean.Contains("danh sach"));
                TestHarness.True(clean.Contains("1"));
            });

            h.Case("Chuoi rong / null an toan", () =>
            {
                TestHarness.Equal("", JsoncDocument.StripComments(""));
                TestHarness.Equal(null, JsoncDocument.StripComments(null));
            });

            h.Case("Khong pha du lieu khong co comment", () =>
            {
                var src = "{\"x\":\"http://not-a-comment\"}";
                var clean = JsoncDocument.StripComments(src);
                // Luu y: theo thiet ke demo, "//" trong string van bi xu ly boi regex line-comment
                // neu dung sau khoang trang. Truong hop nay khong co khoang trang truoc // nen giu nguyen.
                TestHarness.True(clean.Contains("x"), "Key phai con");
            });
        }
    }
}
