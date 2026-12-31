using NUnit.Framework;
using SpiceSharpBehavioral.Parsers;
using System.Collections.Generic;
using SpiceSharpBehavioral.Parsers.Nodes;

namespace SpiceSharpBehavioralTest.Parsers
{
    [TestFixture]
    public class ParserTests
    {
        [TestCaseSource(nameof(SpiceNumbers))]
        [TestCaseSource(nameof(Expressions))]
        public void When_FasterExpression_Expect_Reference(string input, Node expected)
        {
            var lexer = Lexer.FromString(input);
            var actual = Parser.Parse(lexer);
            Assert.That(actual, Is.EqualTo(expected));
        }

        [TestCase("@R1")]
        [TestCase("@R1[resistance")]
        [TestCase("@R1[resistance)")]
        [TestCase("@R1[a b]")]
        [TestCase("@R1[]")]
        [TestCase("@R1[resistance]]")]
        public void When_InvalidProperty_Expect_ParserException(string input)
        {
            var lexer = Lexer.FromString(input);
            Assert.Throws<ParserException>(() => Parser.Parse(lexer));
        }

        public static IEnumerable<TestCaseData> SpiceNumbers
        {
            get
            {
                // Numbers
                yield return new TestCaseData("2e3", Node.Constant(2e3)).SetName("{m}(2e3)"); // Exponential notation
                yield return new TestCaseData("2e-2", Node.Constant(2e-2)).SetName("{m}(2e-2)"); // Exponential notation 2
                yield return new TestCaseData("2.5g", Node.Constant(2.5e9)).SetName("{m}(2.5g)"); // Giga
                yield return new TestCaseData("3.6x", Node.Constant(3.6e6)).SetName("{m}(3.6x)"); // Mega 1
                yield return new TestCaseData("2.6meg", Node.Constant(2.6e6)).SetName("{m}(2.6meg)"); // Mega 2
                yield return new TestCaseData("8.3k", Node.Constant(8.3e3)).SetName("{m}(8.3k)"); // Kilo
                yield return new TestCaseData("2.9m", Node.Constant(2.9e-3)).SetName("{m}(2.9m)"); // Milli
                yield return new TestCaseData("1u", Node.Constant(1e-6)).SetName("{m}(1u)"); // Micro
                yield return new TestCaseData("1\u00b5", Node.Constant(1e-6)).SetName("{m}(1[U+00B5])"); // Micro with the micro sign
                yield return new TestCaseData("1\u03bc", Node.Constant(1e-6)).SetName("{m}(1[U+03BC])"); // Micro with the Greek letter mu
                yield return new TestCaseData("2.5\u00b5F", Node.Constant(2.5e-6)).SetName("{m}(2.5[U+00B5]F)"); // Micro sign with a unit
                yield return new TestCaseData("2.5\u03bcF", Node.Constant(2.5e-6)).SetName("{m}(2.5[U+03BC]F)"); // Greek letter mu with a unit
                yield return new TestCaseData("0.2n", Node.Constant(0.2e-9)).SetName("{m}(0.2n)"); // Nano
                yield return new TestCaseData("2.22p", Node.Constant(2.22E-12)).SetName("{m}(2.22p)"); // Pico - the rounding-off error is due to the multiplication 2.22 * 1e-12.
                yield return new TestCaseData("3.78f", Node.Constant(3.78e-15)).SetName("{m}(3.78f)"); // Femto
                yield return new TestCaseData("3mil", Node.Constant(3 * 25.4e-6)).SetName("{m}(3mil)"); // Mil
                yield return new TestCaseData(".5", Node.Constant(0.5)).SetName("{m}(.5)"); // No leading zero
            }
        }
        public static IEnumerable<TestCaseData> Expressions
        {
            get
            {
                yield return new TestCaseData("1+1", Node.Add(1.0, 1.0)).SetName("{m}(1 + 1)"); // Simple addition
                yield return new TestCaseData("2\u00b5*3\u03bc", Node.Multiply(2e-6, 3e-6)).SetName("{m}(2[U+00B5]*3[U+03BC])"); // Micro inside an expression
                yield return new TestCaseData("5 % 2", Node.Modulo(5.0, 2.0)).SetName("{m}(5 % 2)"); // Modulo with spaces
                yield return new TestCaseData("2*3+4*5", Node.Add(Node.Multiply(2.0, 3.0), Node.Multiply(4.0, 5.0))).SetName("{m}(2 * 3 + 4 * 5)"); // Multiplication precedence
                yield return new TestCaseData("4*5/3", Node.Divide(Node.Multiply(4.0, 5.0), 3.0)).SetName("{m}(4 * 5 / 3)"); // Chaining multiplications
                yield return new TestCaseData("5+--3", Node.Add(5.0, Node.Minus(Node.Minus(3.0)))).SetName("{m}(5 + --3)"); // Right-associative unary operator
                yield return new TestCaseData("3^2", Node.Power(3.0, 2.0)).SetName("{m}(3^2)"); // Power
                yield return new TestCaseData("2^-1", Node.Power(2.0, Node.Minus(1.0))).SetName("{m}(2^-1)"); // Negative exponent
                yield return new TestCaseData("2^+1", Node.Power(2.0, Node.Plus(1.0))).SetName("{m}(2^+1)"); // Exponent with a plus sign
                yield return new TestCaseData("2^--1", Node.Power(2.0, Node.Minus(Node.Minus(1.0)))).SetName("{m}(2^--1)"); // Exponent with multiple signs
                yield return new TestCaseData("-2^2", Node.Minus(Node.Power(2.0, 2.0))).SetName("{m}(-2^2)"); // The base doesn't include the sign
                yield return new TestCaseData("-2^-2", Node.Minus(Node.Power(2.0, Node.Minus(2.0)))).SetName("{m}(-2^-2)"); // Signs on both sides
                yield return new TestCaseData("2^3^2", Node.Power(2.0, Node.Power(3.0, 2.0))).SetName("{m}(2^3^2)"); // Power is right-associative
                yield return new TestCaseData("2^-3^2", Node.Power(2.0, Node.Minus(Node.Power(3.0, 2.0)))).SetName("{m}(2^-3^2)"); // Power is right-associative with a sign
                yield return new TestCaseData("2^-1*3", Node.Multiply(Node.Power(2.0, Node.Minus(1.0)), 3.0)).SetName("{m}(2^-1*3)"); // The exponent doesn't include the multiplication
                yield return new TestCaseData("2^-1+3", Node.Add(Node.Power(2.0, Node.Minus(1.0)), 3.0)).SetName("{m}(2^-1+3)"); // The exponent doesn't include the addition
                yield return new TestCaseData("1&&2", Node.And(1.0, 2.0)).SetName("{m}(1&&2)"); // Logical and without spaces
                yield return new TestCaseData("1&&23", Node.And(1.0, 23.0)).SetName("{m}(1&&23)"); // Logical and with multiple digits
                yield return new TestCaseData("!1", Node.Not(1.0)).SetName("{m}(!1)"); // Logical not
                yield return new TestCaseData("!!1", Node.Not(Node.Not(1.0))).SetName("{m}(!!1)"); // Repeated logical not
                yield return new TestCaseData("!-1", Node.Not(Node.Minus(1.0))).SetName("{m}(!-1)"); // Logical not with another unary operator
                yield return new TestCaseData("!2^3", Node.Not(Node.Power(2.0, 3.0))).SetName("{m}(!2^3)"); // Logical not has a lower precedence than power
                yield return new TestCaseData("!1==2", Node.Equals(Node.Not(1.0), 2.0)).SetName("{m}(!1==2)"); // Logical not has a higher precedence than equality
                yield return new TestCaseData("1&&!(2>3)", Node.And(1.0, Node.Not(Node.GreaterThan(2.0, 3.0)))).SetName("{m}(1&&![2>3])"); // Logical not of parenthesis
                yield return new TestCaseData("2*(3+4)*5", Node.Multiply(Node.Multiply(2.0, Node.Add(3.0, 4.0)), 5.0)).SetName("{m}(\"2 * (3+4) * 5\")"); // Parenthesis
                yield return new TestCaseData("abs(-2*6+7)", Node.Function("abs", Node.Add(Node.Multiply(Node.Minus(2.0), 6.0), 7.0))).SetName("{m}(\"abs(-2*6+7)\")"); // Function
                yield return new TestCaseData("min(-2,6*2)", Node.Function("min", Node.Minus(2.0), Node.Multiply(6.0, 2.0))).SetName("{m}(\"min(-2,6*2)\")"); // Function with multiple arguments
                yield return new TestCaseData("rnd()", Node.Function("rnd")).SetName("{m}(\"rnd()\")"); // Function without arguments
                yield return new TestCaseData("-.14e3", Node.Minus(Node.Constant(0.14e3))).SetName("{m}(-.14e3)");
                yield return new TestCaseData("V(2,0)", Node.Voltage("2", "0"));
                yield return new TestCaseData("@R1[resistance]", Node.Property("R1", "resistance")).SetName("{m}(@R1[resistance])"); // Property
                yield return new TestCaseData("@R1[ resistance ]", Node.Property("R1", "resistance")).SetName("{m}(@R1[ resistance ])"); // Property with spaces
                yield return new TestCaseData("@X1.M-1[gm]", Node.Property("X1.M-1", "gm")).SetName("{m}(@X1.M-1[gm])"); // Property of a name that isn't an identifier
                yield return new TestCaseData("2*@R1[i]^2+1", Node.Add(Node.Multiply(2.0, Node.Power(Node.Property("R1", "i"), 2.0)), 1.0)).SetName("{m}(2*@R1[i]^2+1)"); // Property inside an expression
                yield return new TestCaseData("max(@R1[i],@R2[i])", Node.Function("max", Node.Property("R1", "i"), Node.Property("R2", "i"))).SetName("{m}(\"max(@R1[i],@R2[i])\")"); // Properties as arguments

                // Voltages and currents that are passed to a function
                foreach (var (suffix, function) in new[] { ("r", "real"), ("i", "imag"), ("m", "abs"), ("db", "db"), ("p", "arg") })
                {
                    yield return new TestCaseData($"v{suffix}(a)", Node.Function(function, Node.Voltage("a"))).SetName($"{{m}}(v{suffix}[a])");
                    yield return new TestCaseData($"v{suffix}(a,b)", Node.Function(function, Node.Voltage("a", "b"))).SetName($"{{m}}(v{suffix}[a,b])");
                    yield return new TestCaseData($"i{suffix}(V1)", Node.Function(function, Node.Current("V1"))).SetName($"{{m}}(i{suffix}[V1])");
                }
                yield return new TestCaseData("2*VDB(a)+1", Node.Add(Node.Multiply(2.0, Node.Function("db", Node.Voltage("a"))), 1.0)).SetName("{m}(2*VDB[a]+1)");
            }
        }
    }
}
