using NUnit.Framework;
using SpiceSharp.Components.BehavioralSources;
using SpiceSharpBehavioral.Builders;
using SpiceSharpBehavioral.Builders.Direct;
using SpiceSharpBehavioral.Parsers;
using SpiceSharpBehavioral.Parsers.Nodes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Parsers
{
    /// <summary>
    /// Compares the values of derivatives with central differences.
    /// </summary>
    [TestFixture]
    public class NumericalDerivativesTests
    {
        /// <summary>
        /// Compares the derivatives of an expression to all of its variables with central differences.
        /// Names are not case-sensitive, like in a simulation.
        /// </summary>
        /// <param name="expression">The expression, using V(a), V(b) and V(c) as variables.</param>
        /// <param name="bias">The values of V(a), V(b) and V(c), in that order.</param>
        [TestCaseSource(nameof(Functions))]
        [TestCaseSource(nameof(Operators))]
        public void When_Derive_Expect_CentralDifference(string expression, double[] bias)
        {
            var node = Parser.Parse(Lexer.FromString(expression));
            var ignoreCase = StringComparer.OrdinalIgnoreCase;
            var variables = new HashSet<VariableNode>(new NodeFinder().Build(node), new VariableNodeComparer(ignoreCase, ignoreCase, ignoreCase));
            Assert.That(variables, Has.Count.EqualTo(bias.Length));

            // If all derivatives are zero, the result is null
            var derivatives = new Derivatives { Variables = variables }.Derive(node)
                ?? new Dictionary<VariableNode, Node>();

            foreach (var variable in variables)
            {
                // Variables without a derivative have a derivative of 0
                double actual = derivatives.TryGetValue(variable, out var derivative) ? Evaluate(derivative, bias) : 0.0;
                double expected = CentralDifference(node, bias, GetIndex(variable));

                // NUnit treats NaN and infinity as equal to themselves, which would hide a bad bias point
                Assert.That(double.IsFinite(expected), Is.True, $"{expression} can't be derived numerically to {variable}");
                Assert.That(actual, Is.EqualTo(expected).Within(1e-6 * Math.Max(1.0, Math.Abs(expected))),
                    $"Derivative of {expression} to {variable}");
            }
        }

        /// <summary>
        /// The phase of a real value doesn't depend on that value, so test it with a complex argument too.
        /// </summary>
        [TestCase(1.0, 2.0)]
        [TestCase(1.0, -2.0)]
        [TestCase(-1.0, 2.0)]
        [TestCase(-1.0, -2.0)]
        public void When_DeriveComplexPhase_Expect_CentralDifference(double a, double b)
        {
            const double step = 1e-5;
            var va = VariableNode.Voltage("a");
            var vb = VariableNode.Voltage("b");
            var node = Parser.Parse(Lexer.FromString("arg(V(a)+j*V(b))"));
            var derivatives = new Derivatives { Variables = new HashSet<VariableNode> { va, vb } }.Derive(node);

            var expectedA = (EvaluateComplex(node, a + step, b) - EvaluateComplex(node, a - step, b)) / (2 * step);
            var expectedB = (EvaluateComplex(node, a, b + step) - EvaluateComplex(node, a, b - step)) / (2 * step);
            Assert.That(EvaluateComplex(derivatives[va], a, b), Is.EqualTo(expectedA).Within(1e-6));
            Assert.That(EvaluateComplex(derivatives[vb], a, b), Is.EqualTo(expectedB).Within(1e-6));
        }

        /// <summary>
        /// Constants that are almost 0 or 1 may not be simplified. The other tests have an absolute
        /// tolerance that is too large to see this, so only use a relative one here.
        /// </summary>
        [TestCase("1p*V(a)", 1.5, 1e-12)]
        [TestCase("V(a)*1p", 1.5, 1e-12)]
        [TestCase("-1p*V(a)", 1.5, -1e-12)]
        [TestCase("1e-30*V(a)", 1.5, 1e-30)]
        [TestCase("1e-14*exp(V(a))", 0.0, 1e-14)]
        [TestCase("1e-14*V(a)^2", 1.5, 3e-14)]
        [TestCase("1e-14/V(a)", 2.0, -0.25e-14)]
        [TestCase("V(a)/1e-14", 1.5, 1e14)]
        [TestCase("1.0000001*V(a)", 1.5, 1.0000001)]
        [TestCase("V(a)/1.0000001", 1.5, 1.0 / 1.0000001)]
        public void When_DeriveAlmostZeroOrOne_Expect_Reference(string expression, double bias, double expected)
        {
            var node = Parser.Parse(Lexer.FromString(expression));
            var variable = VariableNode.Voltage("a");
            var derivatives = new Derivatives { Variables = new HashSet<VariableNode> { variable } }.Derive(node);
            Assert.That(derivatives[variable], Is.Not.Null);
            Assert.That(Evaluate(derivatives[variable], new[] { bias }), Is.EqualTo(expected).Within(1e-9 * Math.Abs(expected)));
        }

        /// <summary>
        /// Derivatives that are always zero are left out, instead of being stored as <c>null</c>.
        /// </summary>
        [TestCase("0*V(a)")]
        [TestCase("V(a)*0")]
        [TestCase("-(0*V(a))")]
        [TestCase("+(0*V(a))")]
        [TestCase("0*V(a)+1")]
        [TestCase("0*V(a)+0*V(a)")]
        [TestCase("0*V(a)-0*V(a)")]
        [TestCase("0*V(a)+0*V(b)")]
        [TestCase("0*V(a)/2")]
        [TestCase("(0*V(a))^2")]
        [TestCase("V(a)^0")]
        [TestCase("cos(0*V(a))")]
        [TestCase("cos(0/V(a))")]
        [TestCase("V(a)>0 ? 0*V(a) : 1")]
        [TestCase("if(V(a)>0, 1, 2)")]
        [TestCase("if(V(a), 1, 2)")]
        public void When_DeriveZero_Expect_Null(string expression)
        {
            var node = Parser.Parse(Lexer.FromString(expression));
            var variables = new HashSet<VariableNode>(new NodeFinder().Build(node));
            Assert.That(variables, Is.Not.Empty);
            Assert.That(new Derivatives { Variables = variables }.Derive(node), Is.Null);
        }

        /// <summary>
        /// The derivative of 0/V(a) is a constant 0 instead of <c>null</c>, which the rules need to handle too.
        /// </summary>
        [TestCase("atan2(0/V(a), 0/V(a))")]
        [TestCase("(0/V(a))/(0/V(a))")]
        [TestCase("(0/V(a))%(0/V(a))")]
        public void When_DeriveConstantZero_Expect_Zero(string expression)
        {
            var node = Parser.Parse(Lexer.FromString(expression));
            var variables = new HashSet<VariableNode>(new NodeFinder().Build(node));
            var derivatives = new Derivatives { Variables = variables }.Derive(node)
                ?? new Dictionary<VariableNode, Node>();
            Assert.That(derivatives.Values, Is.All.EqualTo(Node.Zero));
        }

        [TestCase("0*V(a)+V(b)")]
        [TestCase("V(b)-0*V(a)")]
        [TestCase("0*(V(a)+V(b))+V(b)")]
        [TestCase("0*V(a)+0*V(b)+V(b)")]
        public void When_DerivePartlyZero_Expect_OnlyNonZero(string expression)
        {
            var node = Parser.Parse(Lexer.FromString(expression));
            var variables = new HashSet<VariableNode>(new NodeFinder().Build(node));
            Assert.That(variables, Has.Count.EqualTo(2));
            var derivatives = new Derivatives { Variables = variables }.Derive(node);
            Assert.That(derivatives.Keys, Is.EquivalentTo(new[] { VariableNode.Voltage("b") }));
            Assert.That(Evaluate(derivatives[VariableNode.Voltage("b")], new[] { 1.5, 2.5 }), Is.EqualTo(1.0));
        }

        [Test]
        public void When_DefaultRules_Expect_AllCovered()
        {
            var covered = Functions
                .Select(data => Parser.Parse(Lexer.FromString((string)data.Arguments[0])))
                .Cast<FunctionNode>()
                .Select(function => function.Name);
            var missing = DerivativesHelper.Defaults.Keys.Except(covered, StringComparer.OrdinalIgnoreCase);
            Assert.That(missing, Is.Empty);
        }

        private static int GetIndex(VariableNode variable) => char.ToLowerInvariant(variable.Name[0]) - 'a';

        private static double CentralDifference(Node node, double[] bias, int index)
        {
            double step = 1e-5 * Math.Max(1.0, Math.Abs(bias[index]));
            var high = (double[])bias.Clone();
            var low = (double[])bias.Clone();
            high[index] += step;
            low[index] -= step;
            return (Evaluate(node, high) - Evaluate(node, low)) / (high[index] - low[index]);
        }

        private static double Evaluate(Node node, double[] bias)
        {
            var builder = new RealBuilder();
            builder.RegisterDefaultFunctions();
            builder.VariableFound += (sender, args) => args.Result = bias[GetIndex(args.Node)];

            // The functions ddt and idt are normally provided by the simulation. An integration method
            // makes them linear in their argument, with a constant offset that depends on the history.
            builder.FunctionFound += (sender, args) =>
            {
                switch (args.Function.Name)
                {
                    case "ddt": args.Result = 4.0 * args.Builder.Build(args.Function.Arguments[0]) - 3.0; break;
                    case "ddt_slope": args.Result = 4.0 * args.Builder.Build(args.Function.Arguments[0]); break;
                    case "idt": args.Result = args.Builder.Build(args.Function.Arguments[0]) / 4.0 + 3.0; break;
                    case "idt_slope": args.Result = args.Builder.Build(args.Function.Arguments[0]) / 4.0; break;
                }
            };
            return builder.Build(node);
        }

        private static double EvaluateComplex(Node node, double a, double b)
        {
            var builder = new ComplexBuilder();
            builder.RegisterDefaultFunctions();
            builder.VariableFound += (sender, args) => args.Result = args.Node.Name switch
            {
                "a" => a,
                "b" => b,
                _ => Complex.ImaginaryOne
            };
            var result = builder.Build(node);
            Assert.That(result.Imaginary, Is.Zero);
            return result.Real;
        }

        private static TestCaseData Case(string expression, params double[] bias)
            => new TestCaseData(expression, bias).SetName($"{{m}}({expression} at {string.Join(", ", bias.Select(value => FormattableString.Invariant($"{value}")))})");

        /// <summary>
        /// Gets the test cases for operators.
        /// </summary>
        public static IEnumerable<TestCaseData> Operators
        {
            get
            {
                foreach (string exponent in new[] { "2", "3", "-1", "2.5" })
                {
                    yield return Case($"V(a)^{exponent}", 2.0);
                    yield return Case($"V(a)^{exponent}", -2.0);
                }
                yield return Case("V(a)^1", 0.0);
                yield return Case("2^V(a)", 1.5);
                yield return Case("V(a)^V(b)", 2.0, 1.5);

                // The value is 0 around a fractional exponent
                yield return Case("V(a)^V(b)", -2.0, 1.5);

                // The remainder has the sign of the left argument
                yield return Case("V(a)%V(b)", 7.3, 2.0);
                yield return Case("V(a)%V(b)", 7.3, -2.0);
                yield return Case("V(a)%V(b)", -7.3, 2.0);
                yield return Case("V(a)%V(b)", -7.3, -2.0);
                yield return Case("V(a)%V(b)", 1.3, 2.0); // The value is V(a) if it is smaller than V(b)
                yield return Case("V(a)%2", 7.3);
                yield return Case("7.3%V(a)", 2.0);
                yield return Case("7.3%(1-2*V(a))", -0.5);
                yield return Case("(5*V(a))%(1+V(a))", 1.3); // Both arguments depend on the variable

                // Names that differ only in case are the same variable
                yield return Case("V(a)+V(A)", 1.3);
                yield return Case("V(A)-3*V(a)", 1.3);
                yield return Case("V(a)*V(A)", 1.3);
                yield return Case("V(a)/(1+V(A))", 1.3);
                yield return Case("V(a)^V(A)", 1.3);
                yield return Case("(5*V(a))%(1+V(A))", 1.3);
                yield return Case("V(a)>0 ? V(a)^2 : 3*V(A)", 1.3);
                yield return Case("V(a)>0 ? V(a)^2 : 3*V(A)", -1.3);
                yield return Case("(V(a)+V(b))*(V(A)-V(B))", 1.3, 0.4);
            }
        }

        /// <summary>
        /// Gets the test cases for functions. The outer function is the one being tested. The bias points
        /// stay away from points where the function isn't smooth.
        /// </summary>
        public static IEnumerable<TestCaseData> Functions
        {
            get
            {
                // Functions that accept any argument
                var functions = new[]
                {
                    "abs", "sgn", "exp", "sin", "cos", "tan", "sinh", "cosh", "tanh",
                    "atan", "arctan", "ceil", "floor", "nint", "square", "ddt", "idt", "real", "imag", "arg"
                };
                foreach (string function in functions)
                {
                    yield return Case($"{function}(V(a))", 1.3);
                    yield return Case($"{function}(V(a))", -1.3);
                    yield return Case($"{function}(1-2*V(a))", 0.8);
                }
                yield return Case("round(V(a), 1)", 1.23);
                yield return Case("round(V(a), 1)", -1.23);

                // Functions that need an argument between -1 and 1
                foreach (string function in new[] { "asin", "arcsin", "acos", "arccos", "atanh" })
                {
                    yield return Case($"{function}(V(a))", 0.6);
                    yield return Case($"{function}(V(a))", -0.6);
                    yield return Case($"{function}(1-2*V(a))", 0.8);
                }

                // Functions that need a positive argument
                foreach (string function in new[] { "sqrt", "log", "ln", "log10", "db" })
                {
                    yield return Case($"{function}(V(a))", 0.4);
                    yield return Case($"{function}(V(a))", 2.5);
                    yield return Case($"{function}(1-2*V(a))", -1.3);
                }

                // The magnitude in decibels also accepts a negative argument
                yield return Case("db(V(a))", -2.5);
                yield return Case("db(1-2*V(a))", 0.8);

                // Powers
                foreach (string function in new[] { "pow", "pwr", "pwrs" })
                {
                    yield return Case($"{function}(V(a), 3)", 2.0);
                    yield return Case($"{function}(V(a), 2.5)", 2.0);
                    yield return Case($"{function}(V(a), -1)", 2.0);
                    yield return Case($"{function}(2, V(a))", 1.5);
                    yield return Case($"{function}(2, V(a))", -1.5);
                    yield return Case($"{function}(V(a), V(b))", 2.0, 1.5);
                    yield return Case($"{function}(V(a), V(b))", 0.5, -1.5);
                }
                yield return Case("pow(V(a), 2)", -2.0);
                yield return Case("pow(V(a), 3)", -2.0);
                yield return Case("pow(V(a), -1)", -2.0);
                yield return Case("pow(V(a), 2.5)", -2.0);
                yield return Case("pow(V(a), 1)", 0.0);
                yield return Case("pow(V(a), V(b))", -2.0, 1.5); // The value is 0 around a fractional exponent
                foreach (string function in new[] { "pwr", "pwrs" })
                {
                    yield return Case($"{function}(V(a), 2)", -2.0);
                    yield return Case($"{function}(V(a), 3)", -2.0);
                    yield return Case($"{function}(V(a), 2.5)", -2.0);
                    yield return Case($"{function}(V(a), -1)", -2.0);
                    yield return Case($"{function}(-2, V(a))", 1.5);
                    yield return Case($"{function}(V(a), V(b))", -2.0, 1.5);
                    yield return Case($"{function}(V(a), V(b))", -0.5, -1.5);
                }
                yield return Case("pwrs(V(a), 1)", 0.0);

                // Minimum and maximum
                foreach (string function in new[] { "min", "max" })
                {
                    yield return Case($"{function}(V(a), V(b))", 1.0, 2.0);
                    yield return Case($"{function}(V(a), V(b))", 2.0, 1.0);
                    yield return Case($"{function}(V(a), V(b))", -1.0, -2.0);
                    yield return Case($"{function}(V(a), V(b))", -2.0, -1.0);
                    yield return Case($"{function}(2*V(a), 3*V(a))", 1.0);
                    yield return Case($"{function}(2*V(a), 3*V(a))", -1.0);
                }

                // All quadrants
                yield return Case("atan2(V(a), V(b))", 1.0, 2.0);
                yield return Case("atan2(V(a), V(b))", 1.0, -2.0);
                yield return Case("atan2(V(a), V(b))", -1.0, 2.0);
                yield return Case("atan2(V(a), V(b))", -1.0, -2.0);
                yield return Case("atan2(V(a), 2)", -1.0);
                yield return Case("atan2(2, V(a))", -1.0);
                yield return Case("hypot(V(a), V(b))", 1.0, 2.0);
                yield return Case("hypot(V(a), V(b))", 1.0, -2.0);
                yield return Case("hypot(V(a), V(b))", -1.0, 2.0);
                yield return Case("hypot(V(a), V(b))", -1.0, -2.0);
                yield return Case("hypot(V(a), 2)", -1.0);
                yield return Case("hypot(2, V(a))", -1.0);
                yield return Case("hypot(2*V(a), 1-V(a))", 3.0); // Both arguments depend on the variable

                // Both branches
                yield return Case("if(V(a)>V(b), 3*V(a), V(b)^2)", 2.0, 1.0);
                yield return Case("if(V(a)>V(b), 3*V(a), V(b)^2)", 1.0, 2.0);
                yield return Case("if(V(a)>0, V(a)^2, 1)", 1.3);
                yield return Case("if(V(a)>0, V(a)^2, 1)", -1.3);
                yield return Case("if(V(a), 2*V(a), 3*V(a))", 0.8); // The threshold is 0.5
                yield return Case("if(V(a), 2*V(a), 3*V(a))", 0.2);

                // Below, between and above the limits
                yield return Case("limit(V(a), V(b), V(c))", -3.0, -2.0, 1.0);
                yield return Case("limit(V(a), V(b), V(c))", -1.0, -2.0, 1.0);
                yield return Case("limit(V(a), V(b), V(c))", 0.5, -2.0, 1.0);
                yield return Case("limit(V(a), V(b), V(c))", 3.0, -2.0, 1.0);

                // The limits can be swapped
                yield return Case("limit(V(a), V(b), V(c))", -3.0, 1.0, -2.0);
                yield return Case("limit(V(a), V(b), V(c))", -1.0, 1.0, -2.0);
                yield return Case("limit(V(a), V(b), V(c))", 0.5, 1.0, -2.0);
                yield return Case("limit(V(a), V(b), V(c))", 3.0, 1.0, -2.0);
                yield return Case("limit(V(a), 2*V(b), 3*V(b))", 10.0, 1.0); // Both limits depend on the variable
                yield return Case("limit(V(a), 2*V(b), 3*V(b))", 10.0, -1.0);
                yield return Case("limit(V(a), 2*V(b), 3*V(b))", -10.0, 1.0);
                yield return Case("limit(V(a), 2*V(b), 3*V(b))", -10.0, -1.0);

                // Equal limits
                yield return Case("limit(V(a), V(b), V(b))", -3.0, 1.0);
                yield return Case("limit(V(a), V(b), V(b))", 1.0, 1.0);
                yield return Case("limit(V(a), V(b), V(b))", 3.0, 1.0);
            }
        }
    }
}
