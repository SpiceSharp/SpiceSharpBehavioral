using NUnit.Framework;
using SpiceSharp.Components.BehavioralSources;
using SpiceSharpBehavioral.Parsers.Nodes;
using System;
using System.Collections.Generic;

namespace SpiceSharpBehavioralTest.Components
{
    [TestFixture]
    public class VariableNodeComparerTests
    {
        private static IEnumerable<TestCaseData> IgnoreCase
        {
            get
            {
                // Only the comparer for the type of node ignores the case
                var ignoreCase = StringComparer.OrdinalIgnoreCase;
                var ordinal = StringComparer.Ordinal;
                yield return new TestCaseData(new VariableNodeComparer(ignoreCase, ordinal, ordinal),
                    VariableNode.Voltage("IN"), VariableNode.Voltage("in")).SetArgDisplayNames("Voltage");
                yield return new TestCaseData(new VariableNodeComparer(ordinal, ignoreCase, ordinal),
                    VariableNode.Current("VIN"), VariableNode.Current("vin")).SetArgDisplayNames("Current");
                yield return new TestCaseData(new VariableNodeComparer(ordinal, ordinal, ignoreCase),
                    VariableNode.Variable("XI"), VariableNode.Variable("xi")).SetArgDisplayNames("Variable");
            }
        }

        [TestCaseSource(nameof(IgnoreCase))]
        public void When_NamesDifferInCase_Expect_SameHashCode(VariableNodeComparer comparer, VariableNode x, VariableNode y)
        {
            Assert.That(comparer.Equals(x, y), Is.True);
            Assert.That(comparer.GetHashCode(x), Is.EqualTo(comparer.GetHashCode(y)));
        }

        // The lower case of "I" is not "i" in Turkish
        [SetCulture("tr-TR")]
        [TestCaseSource(nameof(IgnoreCase))]
        public void When_NamesDifferInCaseTurkish_Expect_SameHashCode(VariableNodeComparer comparer, VariableNode x, VariableNode y)
        {
            Assert.That(comparer.Equals(x, y), Is.True);
            Assert.That(comparer.GetHashCode(x), Is.EqualTo(comparer.GetHashCode(y)));
        }
    }
}
