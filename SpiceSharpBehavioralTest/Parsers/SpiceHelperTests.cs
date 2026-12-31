using NUnit.Framework;
using SpiceSharpBehavioral.Parsers;
using System;
using System.Collections.Generic;

namespace SpiceSharpBehavioralTest.Parsers
{
    [TestFixture]
    public class SpiceHelperTests
    {
        [TestCaseSource(nameof(Modifiers))]
        public void When_Modifier_Expect_Reference(Func<double, double> modifier, string suffix, double factor)
        {
            Assert.That(modifier(2.5), Is.EqualTo(2.5 * factor).Within(1e-12).Percent);

            // The method should agree with the same modifier in a number literal
            Assert.That(modifier(2.5), Is.EqualTo(SpiceHelper.ParseNumber("2.5" + suffix)).Within(1e-12).Percent);
        }

        public static IEnumerable<TestCaseData> Modifiers
        {
            get
            {
                yield return Modifier(SpiceHelper.f, "f", 1e-15);
                yield return Modifier(SpiceHelper.p, "p", 1e-12);
                yield return Modifier(SpiceHelper.n, "n", 1e-9);
                yield return Modifier(SpiceHelper.u, "u", 1e-6);
                yield return Modifier(SpiceHelper.m, "m", 1e-3);
                yield return Modifier(SpiceHelper.k, "k", 1e3);
                yield return Modifier(SpiceHelper.Meg, "Meg", 1e6);
                yield return Modifier(SpiceHelper.G, "G", 1e9);
                yield return Modifier(SpiceHelper.T, "T", 1e12);
            }
        }

        private static TestCaseData Modifier(Func<double, double> modifier, string suffix, double factor)
            => new TestCaseData(modifier, suffix, factor).SetName($"{{m}}({suffix})");
    }
}
