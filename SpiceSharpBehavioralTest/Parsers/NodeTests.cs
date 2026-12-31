using NUnit.Framework;
using SpiceSharpBehavioral.Parsers.Nodes;
using System.Collections.Generic;

namespace SpiceSharpBehavioralTest.Parsers
{
    [TestFixture]
    public class NodeTests
    {
        [TestCaseSource(nameof(EqualNodes))]
        public void When_EqualNodes_Expect_Equal(Node left, Node right)
        {
            Assert.That(left.Equals(right), Is.True);
            Assert.That(right.Equals(left), Is.True);
            Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
        }

        [TestCaseSource(nameof(DifferentNodes))]
        public void When_DifferentNodes_Expect_NotEqual(Node left, Node right)
        {
            Assert.That(left.Equals(right), Is.False);
            Assert.That(right.Equals(left), Is.False);
        }

        public static IEnumerable<TestCaseData> EqualNodes
        {
            get
            {
                yield return new TestCaseData(Node.Voltage("a"), Node.Voltage("a")).SetName("{m}(V(a), V(a))");
                yield return new TestCaseData(Node.Current("a"), Node.Current("a")).SetName("{m}(I(a), I(a))");
                yield return new TestCaseData(Node.Variable("a"), Node.Variable("a")).SetName("{m}(a, a)");
            }
        }

        public static IEnumerable<TestCaseData> DifferentNodes
        {
            get
            {
                yield return new TestCaseData(Node.Voltage("a"), Node.Voltage("b")).SetName("{m}(V(a), V(b))");

                // The same name, but another type of variable
                yield return new TestCaseData(Node.Voltage("a"), Node.Current("a")).SetName("{m}(V(a), I(a))");
                yield return new TestCaseData(Node.Voltage("a"), Node.Variable("a")).SetName("{m}(V(a), a)");
                yield return new TestCaseData(Node.Current("a"), Node.Variable("a")).SetName("{m}(I(a), a)");

                // Other nodes compare their arguments
                yield return new TestCaseData(Node.Minus(Node.Voltage("a")), Node.Minus(Node.Current("a"))).SetName("{m}(-V(a), -I(a))");
                yield return new TestCaseData(Node.Add(Node.Voltage("a"), Node.One), Node.Add(Node.Current("a"), Node.One)).SetName("{m}(V(a)+1, I(a)+1)");
                yield return new TestCaseData(Node.Function("sin", Node.Voltage("a")), Node.Function("sin", Node.Current("a"))).SetName("{m}(sin(V(a)), sin(I(a)))");
            }
        }
    }
}
