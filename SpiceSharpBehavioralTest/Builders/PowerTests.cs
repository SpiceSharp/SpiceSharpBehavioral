using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Simulations;
using SpiceSharpBehavioral;
using SpiceSharpBehavioral.Builders;
using SpiceSharpBehavioral.Builders.Direct;
using SpiceSharpBehavioral.Builders.Functions;
using SpiceSharpBehavioral.Parsers;
using SpiceSharpBehavioral.Parsers.Nodes;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Builders
{
    /// <summary>
    /// Tests the values and slopes of powers in all builders. A negative base follows ngspice.
    /// </summary>
    [TestFixture]
    public class PowerTests
    {
        [TestCaseSource(nameof(Powers))]
        public void When_Power_Expect_Reference(string expression, double bias, double value, double slope)
        {
            var node = Parser.Parse(Lexer.FromString(expression));
            var variable = VariableNode.Voltage("a");
            var derivative = new Derivatives { Variables = new HashSet<VariableNode> { variable } }.Derive(node)[variable];

            Assert.Multiple(() =>
            {
                foreach (var pair in Builders)
                {
                    Compare(pair.Value(node, bias), value, $"{pair.Key}, value");
                    Compare(pair.Value(derivative, bias), slope, $"{pair.Key}, slope");
                }
            });
        }

        /// <summary>
        /// The slope of a root is infinite at 0, but the fudge factor keeps it finite. All builders need
        /// to use it, or the small-signal gain differs from the slope at the operating point.
        /// </summary>
        [Test]
        public void When_SignedRootAtZero_Expect_SameSlope()
        {
            var node = Parser.Parse(Lexer.FromString("pwrs(V(a), 0.5)"));
            var variable = VariableNode.Voltage("a");
            var derivative = new Derivatives { Variables = new HashSet<VariableNode> { variable } }.Derive(node)[variable];
            double expected = 0.5 / Math.Sqrt(HelperFunctions.FudgeFactor);

            Assert.Multiple(() =>
            {
                foreach (var pair in Builders)
                    Assert.That(pair.Value(derivative, 0.0).Real, Is.EqualTo(expected).Within(1e-9 * expected), pair.Key);
            });
        }

        [Test]
        public void When_ExponentHasRoundingError_Expect_WholeNumber()
        {
            // The sums are 0.30000000000000004 / 0.1 = 3.0000000000000004 and 5.55e-17
            Assert.That(HelperFunctions.Pow(-2.0, (0.1 + 0.2) / 0.1), Is.EqualTo(-8.0));
            Assert.That(HelperFunctions.Pow(-2.0, 0.1 + 0.2 - 0.3), Is.EqualTo(1.0));
            Assert.That(HelperFunctions.Pow(-2.0, 3.0 + 1e-9), Is.EqualTo(0.0));
        }

        [Test]
        public void When_ExponentIsNaN_Expect_NaN()
        {
            Assert.That(HelperFunctions.Pow(-2.0, double.NaN), Is.NaN);
        }

        [Test]
        public void When_ComplexArguments_Expect_ComplexPower()
        {
            var imaginary = HelperFunctions.Pow(new Complex(0.0, 2.0), 2.0);
            Assert.That(imaginary.Real, Is.EqualTo(-4.0).Within(1e-12));
            Assert.That(imaginary.Imaginary, Is.EqualTo(0.0).Within(1e-12));

            var x = new Complex(-1.0, 2.0);
            var y = new Complex(0.5, -0.25);
            Assert.That(HelperFunctions.Pow(x, y), Is.EqualTo(Complex.Pow(x, y)));
            Assert.That(HelperFunctions.Pow(-2.0, y), Is.EqualTo(Complex.Pow(-2.0, y)));
        }

        private static void Compare(Complex actual, double expected, string message)
        {
            Assert.That(actual.Real, Is.EqualTo(expected).Within(1e-12), message);
            Assert.That(actual.Imaginary, Is.EqualTo(0.0).Within(1e-12), message);
        }

        private static readonly Dictionary<string, Func<Node, double, Complex>> Builders = new Dictionary<string, Func<Node, double, Complex>>
        {
            { nameof(RealBuilder), (node, bias) =>
                {
                    var builder = new RealBuilder();
                    builder.RegisterDefaultFunctions();
                    builder.VariableFound += (sender, args) => args.Result = bias;
                    return builder.Build(node);
                }
            },
            { nameof(ComplexBuilder), (node, bias) =>
                {
                    var builder = new ComplexBuilder();
                    builder.RegisterDefaultFunctions();
                    builder.VariableFound += (sender, args) => args.Result = bias;
                    return builder.Build(node);
                }
            },
            { nameof(RealFunctionBuilder), (node, bias) =>
                {
                    var builder = new RealFunctionBuilder();
                    builder.RegisterDefaultFunctions();
                    builder.VariableFound += (sender, args) => args.Variable = new GetSetVariable<double>("a", Units.Volt) { Value = bias };
                    return builder.Build(node).Invoke();
                }
            },
            { nameof(ComplexFunctionBuilder), (node, bias) =>
                {
                    var builder = new ComplexFunctionBuilder();
                    builder.RegisterDefaultFunctions();
                    builder.VariableFound += (sender, args) => args.Variable = new GetSetVariable<Complex>("a", Units.Volt) { Value = bias };
                    return builder.Build(node).Invoke();
                }
            }
        };

        public static IEnumerable<TestCaseData> Powers
        {
            get
            {
                foreach (string format in new[] { "V(a)^{0}", "pow(V(a), {0})" })
                {
                    TestCaseData Case(string exponent, double bias, double value, double slope)
                    {
                        string expression = string.Format(format, exponent);
                        return new TestCaseData(expression, bias, value, slope).SetName($"{{m}}({expression} at {bias})");
                    }

                    yield return Case("2", 2.0, 4.0, 4.0);
                    yield return Case("2", -2.0, 4.0, -4.0);
                    yield return Case("3", 2.0, 8.0, 12.0);
                    yield return Case("3", -2.0, -8.0, 12.0);
                    yield return Case("-1", 2.0, 0.5, -0.25);
                    yield return Case("-1", -2.0, -0.5, -0.25);
                    yield return Case("2.5", 2.0, 4.0 * Math.Sqrt(2.0), 5.0 * Math.Sqrt(2.0));
                    yield return Case("2.5", -2.0, 0.0, 0.0);
                    yield return Case("1", 0.0, 0.0, 1.0);
                }

                // The symmetrical and antisymmetrical powers of the magnitude
                foreach (string function in new[] { "pwr", "pwrs" })
                {
                    double sign = function == "pwr" ? 1.0 : -1.0;
                    TestCaseData Case(string exponent, double bias, double value, double slope)
                        => new TestCaseData($"{function}(V(a), {exponent})", bias, value, slope).SetName($"{{m}}({function}(V(a), {exponent}) at {bias})");

                    yield return Case("2", 2.0, 4.0, 4.0);
                    yield return Case("2", -2.0, sign * 4.0, -sign * 4.0);
                    yield return Case("3", 2.0, 8.0, 12.0);
                    yield return Case("3", -2.0, sign * 8.0, -sign * 12.0);
                    yield return Case("-1", 2.0, 0.5, -0.25);
                    yield return Case("-1", -2.0, sign * 0.5, sign * 0.25);
                    yield return Case("2.5", 2.0, 4.0 * Math.Sqrt(2.0), 5.0 * Math.Sqrt(2.0));
                    yield return Case("2.5", -2.0, sign * 4.0 * Math.Sqrt(2.0), -sign * 5.0 * Math.Sqrt(2.0));
                }
                yield return new TestCaseData("pwrs(V(a), 1)", 0.0, 0.0, 1.0).SetName("{m}(pwrs(V(a), 1) at 0)");
            }
        }
    }
}
