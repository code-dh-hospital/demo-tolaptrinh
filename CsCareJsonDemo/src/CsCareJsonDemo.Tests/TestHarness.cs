using System;
using System.Collections.Generic;

namespace CsCareJsonDemo.Tests
{
    // Test harness tối giản (không phụ thuộc xUnit/NUnit) — chạy được ở mọi môi trường .NET.
    public sealed class TestHarness
    {
        private int _pass;
        private int _fail;
        private readonly List<string> _failures = new List<string>();
        private string _current = "(none)";

        public void Case(string name, Action body)
        {
            _current = name;
            try
            {
                body();
                _pass++;
                Console.WriteLine("  [PASS] " + name);
            }
            catch (AssertException ex)
            {
                _fail++;
                _failures.Add(name + " -> " + ex.Message);
                Console.WriteLine("  [FAIL] " + name + " -> " + ex.Message);
            }
            catch (Exception ex)
            {
                _fail++;
                _failures.Add(name + " -> EXCEPTION: " + ex.GetType().Name + ": " + ex.Message);
                Console.WriteLine("  [ERR ] " + name + " -> " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        public void Section(string title)
        {
            Console.WriteLine();
            Console.WriteLine("== " + title + " ==");
        }

        public int Summary()
        {
            Console.WriteLine();
            Console.WriteLine("=====================================");
            Console.WriteLine(string.Format("Tong: {0} | PASS: {1} | FAIL: {2}", _pass + _fail, _pass, _fail));
            if (_failures.Count > 0)
            {
                Console.WriteLine("--- Chi tiet loi ---");
                foreach (var f in _failures)
                {
                    Console.WriteLine("  * " + f);
                }
            }
            Console.WriteLine("=====================================");
            return _fail == 0 ? 0 : 1;
        }

        // ==== Assertions ====
        public static void True(bool cond, string msg = null)
        {
            if (!cond) throw new AssertException(msg ?? "Expected true.");
        }

        public static void False(bool cond, string msg = null)
        {
            if (cond) throw new AssertException(msg ?? "Expected false.");
        }

        public static void Equal(object expected, object actual, string msg = null)
        {
            var e = expected == null ? "null" : expected.ToString();
            var a = actual == null ? "null" : actual.ToString();
            if (!object.Equals(expected, actual))
            {
                throw new AssertException((msg ?? "Not equal") + " | expected=<" + e + "> actual=<" + a + ">");
            }
        }

        public static void EqualNum(double expected, double actual, double tol = 1e-9, string msg = null)
        {
            if (Math.Abs(expected - actual) > tol)
            {
                throw new AssertException((msg ?? "Number not equal") + " | expected=" + expected + " actual=" + actual);
            }
        }

        public static void NotNull(object o, string msg = null)
        {
            if (o == null) throw new AssertException(msg ?? "Expected not null.");
        }
    }

    public sealed class AssertException : Exception
    {
        public AssertException(string message) : base(message) { }
    }
}
