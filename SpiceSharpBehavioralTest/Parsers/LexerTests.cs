using NUnit.Framework;
using SpiceSharpBehavioral.Parsers;
using System.Collections.Generic;

namespace SpiceSharpBehavioralTest.Parsers
{
    [TestFixture]
    public class LexerTests
    {
        [TestCaseSource(typeof(LexerTestData), nameof(LexerTestData.Numbers))]
        public void When_Number_Expect_Token(string input)
        {
            var lexer = Lexer.FromString(input);
            Assert.That(lexer.Type, Is.EqualTo(TokenType.Number));
            Assert.That(lexer.Content, Is.EqualTo(input));
        }

        [TestCaseSource(typeof(LexerTestData), nameof(LexerTestData.Identifiers))]
        public void When_Identifier_Expect_Token(string input)
        {
            var lexer = Lexer.FromString(input);
            Assert.That(lexer.Type, Is.EqualTo(TokenType.Identifier));
            Assert.That(lexer.Content, Is.EqualTo(input));
            lexer.Next();
            Assert.That(lexer.Type, Is.EqualTo(TokenType.EndOfExpression));
        }

        [TestCaseSource(typeof(LexerTestData), nameof(LexerTestData.Operators))]
        public void When_Operator_Expect_Token(string input, TokenType expected)
        {
            var lexer = Lexer.FromString(input);
            Assert.That(lexer.Type, Is.EqualTo(expected));
        }

        [TestCase("&&", TokenType.And)]
        [TestCase("&", TokenType.Unknown)]
        [TestCase("||", TokenType.Or)]
        [TestCase("|", TokenType.Unknown)]
        public void When_LogicalOperatorAtEnd_Expect_Token(string input, TokenType expected)
        {
            var lexer = Lexer.FromString("1" + input);
            lexer.Next();
            Assert.That(lexer.Type, Is.EqualTo(expected));
            Assert.That(lexer.Content, Is.EqualTo(input));
            lexer.Next();
            Assert.That(lexer.Type, Is.EqualTo(TokenType.EndOfExpression));
        }

        [TestCaseSource(typeof(LexerTestData), nameof(LexerTestData.Sequences))]
        public void When_Sequence_Expect_Tokens(string input, TokenType[] expected)
        {
            var lexer = Lexer.FromString(input);
            foreach (var token in expected)
            {
                Assert.That(lexer.Type, Is.EqualTo(token));
                lexer.Next();
            }
        }

        [Test]
        public void When_Nodes_Expect_Identifiers()
        {
            var lexer = Lexer.FromString("V(a_2.8, 2&#@;k");
            Assert.That(lexer.Type, Is.EqualTo(TokenType.Identifier));
            lexer.Next();
            Assert.That(lexer.Type, Is.EqualTo(TokenType.LeftParenthesis));
            lexer.Next(); lexer.ContinueWhileNode();
            Assert.That(lexer.Content, Is.EqualTo("a_2.8"));
            lexer.Next();
            Assert.That(lexer.Type, Is.EqualTo(TokenType.Comma));
            lexer.Next(); lexer.ContinueWhileNode();
            Assert.That(lexer.Content, Is.EqualTo(@"2&#@;k"));
            lexer.Next();
            Assert.That(lexer.Type, Is.EqualTo(TokenType.EndOfExpression));
        }
    }

    public class LexerTestData
    {
        public static IEnumerable<TestCaseData> Numbers
        {
            get
            {
                yield return new TestCaseData("5");
                yield return new TestCaseData("4.");
                yield return new TestCaseData("3.5");
                yield return new TestCaseData("2e");
                yield return new TestCaseData("3fF");
                yield return new TestCaseData("2.5e2");
                yield return new TestCaseData("8.9e-8");
                yield return new TestCaseData("1.");
                yield return new TestCaseData("2.e2A");
                yield return new TestCaseData("2e3");
                yield return new TestCaseData(".2");
                yield return new TestCaseData("1\u00b5").SetName("{m}(1[U+00B5])"); // Micro sign
                yield return new TestCaseData("1\u03bc").SetName("{m}(1[U+03BC])"); // Greek letter mu
                yield return new TestCaseData("2.5\u00b5F").SetName("{m}(2.5[U+00B5]F)"); // Micro sign with a unit
                yield return new TestCaseData("2.5\u03bcF").SetName("{m}(2.5[U+03BC]F)"); // Greek letter mu with a unit
            }
        }
        public static IEnumerable<TestCaseData> Identifiers
        {
            get
            {
                yield return new TestCaseData("x");
                yield return new TestCaseData("time");
                yield return new TestCaseData("x1");
                yield return new TestCaseData("TIME");
                yield return new TestCaseData("x_");
                yield return new TestCaseData("_");
                yield return new TestCaseData("a_1B");
            }
        }
        public static IEnumerable<TestCaseData> Operators
        {
            get
            {
                yield return new TestCaseData("+", TokenType.Plus);
                yield return new TestCaseData("+", TokenType.Plus);
                yield return new TestCaseData("-", TokenType.Minus);
                yield return new TestCaseData("*", TokenType.Times);
                yield return new TestCaseData("/", TokenType.Divide);
                yield return new TestCaseData(".", TokenType.Dot);
                yield return new TestCaseData("%", TokenType.Mod);
                yield return new TestCaseData("&&", TokenType.And);
                yield return new TestCaseData("||", TokenType.Or);
                yield return new TestCaseData("=", TokenType.Assign);
                yield return new TestCaseData("==", TokenType.Equals);
                yield return new TestCaseData("!=", TokenType.NotEquals);
                yield return new TestCaseData("<", TokenType.LessThan);
                yield return new TestCaseData(">", TokenType.GreaterThan);
                yield return new TestCaseData("<=", TokenType.LessEqual);
                yield return new TestCaseData(">=", TokenType.GreaterEqual);
                yield return new TestCaseData("!", TokenType.Bang);
                yield return new TestCaseData("?", TokenType.Huh);
                yield return new TestCaseData(":", TokenType.Colon);
                yield return new TestCaseData(",", TokenType.Comma);
                yield return new TestCaseData("^", TokenType.Power);
                yield return new TestCaseData("", TokenType.EndOfExpression);
                yield return new TestCaseData("(", TokenType.LeftParenthesis);
                yield return new TestCaseData(")", TokenType.RightParenthesis);
                yield return new TestCaseData("[", TokenType.LeftIndex);
                yield return new TestCaseData("]", TokenType.RightIndex);
                yield return new TestCaseData("@", TokenType.At);
            }
        }
        public static IEnumerable<TestCaseData> Sequences
        {
            get
            {
                yield return new TestCaseData(
                    "5+a > 2 ? 2u*3k : (-8 / 5)", 
                    new[] { TokenType.Number, TokenType.Plus, TokenType.Identifier, TokenType.GreaterThan, TokenType.Number,
                        TokenType.Huh, TokenType.Number, TokenType.Times, TokenType.Number,
                        TokenType.Colon, TokenType.LeftParenthesis, TokenType.Minus, TokenType.Number, TokenType.Divide, TokenType.Number, TokenType.RightParenthesis,
                        TokenType.EndOfExpression });
                yield return new TestCaseData(
                    "1&&2",
                    new[] { TokenType.Number, TokenType.And, TokenType.Number, TokenType.EndOfExpression });
                yield return new TestCaseData(
                    "1&(2)",
                    new[] { TokenType.Number, TokenType.Unknown, TokenType.LeftParenthesis, TokenType.Number, TokenType.RightParenthesis,
                        TokenType.EndOfExpression });
            }
        }
    }
}
