using System;
using System.IO;

namespace CsCareJsonDemo.Tests
{
    internal static class Program
    {
        // Đường dẫn tới DemoData: cho phép truyền qua args[0], nếu không thì tự dò ngược.
        public static string DemoDataFolder { get; private set; }
        public static string TablesFolder { get; private set; }
        public static string PhieuFolder { get; private set; }

        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            DemoDataFolder = args.Length > 0 && Directory.Exists(args[0])
                ? args[0]
                : ResolveDemoData();

            if (DemoDataFolder == null)
            {
                Console.WriteLine("KHONG tim thay thu muc DemoData. Truyen duong dan qua arg[0].");
                return 2;
            }
            TablesFolder = Path.Combine(DemoDataFolder, "Tables");
            PhieuFolder = Path.Combine(DemoDataFolder, "Phieu");

            Console.WriteLine("DemoData: " + DemoDataFolder);

            var h = new TestHarness();

            JsoncTests.Run(h);
            CatalogTests.Run(h);
            RoundTripTests.Run(h);
            ValueTokenMapperTests.Run(h);
            MaHoaParserTests.Run(h);
            ValidatorTests.Run(h);
            PagingTests.Run(h);
            RendererTests.Run(h);
            SamplePhieuTests.Run(h);

            return h.Summary();
        }

        // Dò ngược từ thư mục chạy tới khi gặp DemoData (giống form ResolveDemoDataFolder).
        private static string ResolveDemoData()
        {
            var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (var i = 0; i < 10 && dir != null; i++)
            {
                var candidate = Path.Combine(dir.FullName, "DemoData");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                dir = dir.Parent;
            }
            return null;
        }
    }
}
