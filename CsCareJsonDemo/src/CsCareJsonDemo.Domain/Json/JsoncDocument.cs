using System.Text.RegularExpressions;

namespace CsCareJsonDemo.Domain.Json
{
    // Bỏ comment JSONC (// và /* */) trước khi deserialize.
    // Newtonsoft.Json không parse JSONC trực tiếp nên phải làm sạch ở bước này.
    // Lưu ý demo: dữ liệu không chứa "//" hay "/*" bên trong string literal.
    public static class JsoncDocument
    {
        private static readonly Regex BlockComment =
            new Regex(@"/\*.*?\*/", RegexOptions.Singleline | RegexOptions.Compiled);

        private static readonly Regex LineComment =
            new Regex(@"(^|\s)//.*$", RegexOptions.Multiline | RegexOptions.Compiled);

        public static string StripComments(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            text = BlockComment.Replace(text, string.Empty);
            text = LineComment.Replace(text, "$1");
            return text;
        }
    }
}
