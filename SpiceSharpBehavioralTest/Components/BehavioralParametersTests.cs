using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Components.BehavioralSources;
using SpiceSharp.Simulations;
using SpiceSharpBehavioral.Parsers;
using SpiceSharpBehavioral.Parsers.Nodes;
using System;

namespace SpiceSharpBehavioralTest.Components
{
    [TestFixture]
    public class BehavioralParametersTests
    {
        private static Node Parse(string expression) => Parser.Parse(Lexer.FromString(expression));

        [Test]
        public void When_FunctionReadRepeatedly_Expect_ParsedOnce()
        {
            int count = 0;
            var parameters = new Parameters
            {
                Expression = "2*V(a)",
                ParseAction = e => { count++; return Parse(e); }
            };

            var function = parameters.Function;
            Assert.That(function, Is.EqualTo(Parse("2*V(a)")));
            Assert.That(parameters.Function, Is.SameAs(function));
            Assert.That(parameters.VoltageNodes, Is.EqualTo(new[] { "a" }));
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void When_Simulated_Expect_ParsedOnce()
        {
            int count = 0;
            var source = new BehavioralVoltageSource("B1", "out", "0", "2*V(in)");
            source.Parameters.ParseAction = e => { count++; return Parse(e); };
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 1.0),
                source);

            var op = new OP("op");
            foreach (int _ in op.Run(ckt))
                Assert.That(op.GetVoltage("out"), Is.EqualTo(2.0).Within(1e-9));
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void When_ExpressionChanged_Expect_ParsedAgain()
        {
            var parameters = new Parameters { Expression = "V(a)" };
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(a)")));

            parameters.Expression = "V(b)";
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(b)")));

            parameters.Expression = null;
            Assert.That(parameters.Function, Is.Null);
        }

        [Test]
        public void When_ParseActionChanged_Expect_ParsedAgain()
        {
            var parameters = new Parameters { Expression = "V(a)" };
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(a)")));

            parameters.ParseAction = e => Parse($"2*{e}");
            Assert.That(parameters.Function, Is.EqualTo(Parse("2*V(a)")));
        }

        [Test]
        public void When_ParsingFails_Expect_ParsedAgain()
        {
            // A failure shouldn't leave the function of the previous expression
            bool fail = false;
            var parameters = new Parameters
            {
                Expression = "V(a)",
                ParseAction = e => fail ? throw new InvalidOperationException() : Parse(e)
            };
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(a)")));

            fail = true;
            parameters.Expression = "V(b)";
            Assert.Throws<InvalidOperationException>(() => _ = parameters.Function);
            Assert.Throws<InvalidOperationException>(() => _ = parameters.Function);

            fail = false;
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(b)")));
        }

        [Test]
        public void When_CloneChanged_Expect_OriginalUnchanged()
        {
            var parameters = new Parameters { Expression = "V(a)" };
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(a)")));

            var clone = parameters.Clone();
            Assert.That(clone.Function, Is.EqualTo(Parse("V(a)")));

            clone.Expression = "V(b)";
            Assert.That(clone.Function, Is.EqualTo(Parse("V(b)")));
            Assert.That(parameters.Function, Is.EqualTo(Parse("V(a)")));
        }
    }
}
