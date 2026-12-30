using NUnit.Framework;
using SpiceSharpBehavioral.Builders;
using SpiceSharpBehavioral.Parsers.Nodes;
using System.Collections.Generic;

namespace SpiceSharpBehavioralTest.Builders
{
    [TestFixture]
    public class NodeReplacerTests
    {
        [Test]
        public void When_BuildProperty_Expect_Unchanged()
        {
            var replacer = new NodeReplacer();
            var property = Node.Property("R1", "resistance");
            Assert.That(replacer.Build(property), Is.SameAs(property));
        }

        [Test]
        public void When_BuildVariableWithProperty_Expect_OnlyVariableReplaced()
        {
            var replacer = new NodeReplacer
            {
                Map = new Dictionary<VariableNode, Node> { { Node.Variable("x"), Node.Voltage("a") } }
            };
            var property = Node.Property("R1", "resistance");
            Assert.That(replacer.Build(Node.Variable("x") * property), Is.EqualTo(Node.Voltage("a") * property));
        }

        [Test]
        public void When_BuildUnrecognizedNode_Expect_BuildNodeResult()
        {
            var replacer = new CustomNodeReplacer();
            Assert.That(replacer.Build(new CustomNode() * 2.0), Is.EqualTo(Node.Voltage("a") * 2.0));
        }

        private class CustomNode : Node
        {
            public CustomNode()
                : base((NodeTypes)(-1))
            {
            }
        }

        private class CustomNodeReplacer : NodeReplacer
        {
            protected override Node BuildNode(Node node)
                => node is CustomNode ? Node.Voltage("a") : base.BuildNode(node);
        }
    }
}
