using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Entities;
using SpiceSharp.Simulations;
using System;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Components
{
    /// <summary>
    /// Tests for the currents of Laplace sources.
    /// </summary>
    [TestFixture]
    public class LaplaceCurrentTests
    {
        /// <summary>
        /// Creates a voltage-controlled current source with a load of 2 ohm, and a
        /// behavioral source that uses its current.
        /// </summary>
        private static Circuit CreateCurrentSource(IEntity input, double delay = 0.0)
            => new(
                input,
                new LaplaceVoltageControlledCurrentSource("G1", "0", "out", "in", "0", new[] { 3.0, 1e-6 }, new[] { 1.0, 1e-6 }, delay),
                new Resistor("R1", "out", "0", 2.0),
                new BehavioralVoltageSource("B1", "b", "0", "5*I(G1)"));

        /// <summary>
        /// Creates a current-controlled current source with a load of 2 ohm, and a
        /// behavioral source that uses its current. The current through V1 is -V(in).
        /// </summary>
        private static Circuit CreateCurrentControlledCurrentSource(IEntity input, double delay = 0.0)
            => new(
                input,
                new Resistor("Rin", "in", "0", 1.0),
                new LaplaceCurrentControlledCurrentSource("F1", "0", "out", "V1", new[] { 3.0, 1e-6 }, new[] { 1.0, 1e-6 }, delay),
                new Resistor("R1", "out", "0", 2.0),
                new BehavioralVoltageSource("B1", "b", "0", "5*I(F1)"));

        /// <summary>
        /// Creates a current-controlled voltage source with a load of 2 ohm, and
        /// sources that use its current.
        /// </summary>
        private static Circuit CreateVoltageSource(IEntity input)
            => new(
                input,
                new Resistor("Rin", "in", "0", 1.0),
                new LaplaceCurrentControlledVoltageSource("H1", "out", "0", "V1", new[] { 3.0, 1e-6 }, new[] { 1.0, 1e-6 }),
                new Resistor("R1", "out", "0", 2.0),
                new BehavioralVoltageSource("B1", "b", "0", "5*I(H1)"),
                new CurrentControlledCurrentSource("F1", "0", "f", "H1", 5.0),
                new Resistor("R2", "f", "0", 1.0));

        [Test]
        public void When_CurrentSourceOP_Expect_Reference()
        {
            var ckt = CreateCurrentSource(new VoltageSource("V1", "in", "0", 2.0));
            var op = new OP("op");
            var current = new RealPropertyExport(op, "G1", "i");
            var b = new RealVoltageExport(op, "b");
            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(current.Value, Is.EqualTo(6.0).Within(1e-9));
                Assert.That(b.Value, Is.EqualTo(30.0).Within(1e-9));
            }
        }

        [TestCase(0.0)]
        [TestCase(2.5e-6)]
        [TestCase(2e-8)]
        public void When_CurrentSourceTransient_Expect_Reference(double delay)
        {
            var ckt = CreateCurrentSource(new VoltageSource("V1", "in", "0", new Sine(0.5, 1, 1e5)), delay);
            var tran = new Transient("tran", 1e-7, 2e-5, 1e-7);
            var current = new RealPropertyExport(tran, "G1", "i");
            var output = new RealVoltageExport(tran, "out");
            var b = new RealVoltageExport(tran, "b");
            double max = 0.0;
            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(current.Value, Is.EqualTo(output.Value / 2.0).Within(1e-9), $"at {tran.Time}");
                Assert.That(b.Value, Is.EqualTo(5.0 * current.Value).Within(1e-9), $"at {tran.Time}");
                max = Math.Max(max, current.Value);
            }
            Assert.That(max, Is.GreaterThan(3.0));
        }

        [Test]
        public void When_CurrentSourceAC_Expect_Reference()
        {
            var ckt = CreateCurrentSource(new VoltageSource("V1", "in", "0", 2.0).SetParameter("acmag", 1.0), 1e-6);
            var ac = new AC("ac", new DecadeSweep(1e3, 1e7, 5));
            var current = new ComplexPropertyExport(ac, "G1", "i");
            var bias = new RealPropertyExport(ac, "G1", "i");
            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                var s = new Complex(0.0, 2.0 * Math.PI * ac.Frequency);
                var expected = (3.0 + 1e-6 * s) / (1.0 + 1e-6 * s) * Complex.Exp(-s * 1e-6);
                Assert.That((current.Value - expected).Magnitude, Is.LessThan(1e-9));
                Assert.That(bias.Value, Is.EqualTo(6.0).Within(1e-9));
            }
        }

        [Test]
        public void When_CurrentControlledCurrentSourceOP_Expect_Reference()
        {
            var ckt = CreateCurrentControlledCurrentSource(new VoltageSource("V1", "in", "0", 2.0));
            var op = new OP("op");
            var current = new RealPropertyExport(op, "F1", "i");
            var b = new RealVoltageExport(op, "b");
            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(current.Value, Is.EqualTo(-6.0).Within(1e-9));
                Assert.That(b.Value, Is.EqualTo(-30.0).Within(1e-9));
            }
        }

        [TestCase(0.0)]
        [TestCase(2.5e-6)]
        [TestCase(2e-8)]
        public void When_CurrentControlledCurrentSourceTransient_Expect_Reference(double delay)
        {
            var ckt = CreateCurrentControlledCurrentSource(new VoltageSource("V1", "in", "0", new Sine(0.5, 1, 1e5)), delay);
            var tran = new Transient("tran", 1e-7, 2e-5, 1e-7);
            var current = new RealPropertyExport(tran, "F1", "i");
            var output = new RealVoltageExport(tran, "out");
            var b = new RealVoltageExport(tran, "b");
            double min = 0.0;
            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(current.Value, Is.EqualTo(output.Value / 2.0).Within(1e-9), $"at {tran.Time}");
                Assert.That(b.Value, Is.EqualTo(5.0 * current.Value).Within(1e-9), $"at {tran.Time}");
                min = Math.Min(min, current.Value);
            }
            Assert.That(min, Is.LessThan(-3.0));
        }

        [Test]
        public void When_CurrentControlledCurrentSourceAC_Expect_Reference()
        {
            var ckt = CreateCurrentControlledCurrentSource(new VoltageSource("V1", "in", "0", 2.0).SetParameter("acmag", 1.0), 1e-6);
            var ac = new AC("ac", new DecadeSweep(1e3, 1e7, 5));
            var current = new ComplexPropertyExport(ac, "F1", "i");
            var bias = new RealPropertyExport(ac, "F1", "i");
            var b = new ComplexVoltageExport(ac, "b");
            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                var s = new Complex(0.0, 2.0 * Math.PI * ac.Frequency);
                var expected = -(3.0 + 1e-6 * s) / (1.0 + 1e-6 * s) * Complex.Exp(-s * 1e-6);
                Assert.That((current.Value - expected).Magnitude, Is.LessThan(1e-9));
                Assert.That((b.Value - 5.0 * expected).Magnitude, Is.LessThan(1e-9));
                Assert.That(bias.Value, Is.EqualTo(-6.0).Within(1e-9));
            }
        }

        [Test]
        public void When_VoltageSourceOP_Expect_Reference()
        {
            // The current through V1 is -2A
            var ckt = CreateVoltageSource(new VoltageSource("V1", "in", "0", 2.0));
            var op = new OP("op");
            var current = new RealCurrentExport(op, "H1");
            var b = new RealVoltageExport(op, "b");
            var f = new RealVoltageExport(op, "f");
            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(current.Value, Is.EqualTo(3.0).Within(1e-9));
                Assert.That(b.Value, Is.EqualTo(15.0).Within(1e-9));
                Assert.That(f.Value, Is.EqualTo(15.0).Within(1e-9));
            }
        }

        [Test]
        public void When_VoltageSourceTransient_Expect_Reference()
        {
            var ckt = CreateVoltageSource(new VoltageSource("V1", "in", "0", new Sine(0.5, 1, 1e5)));
            var tran = new Transient("tran", 1e-7, 2e-5, 1e-7);
            var current = new RealCurrentExport(tran, "H1");
            var output = new RealVoltageExport(tran, "out");
            var b = new RealVoltageExport(tran, "b");
            var f = new RealVoltageExport(tran, "f");
            double max = 0.0;
            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(current.Value, Is.EqualTo(-output.Value / 2.0).Within(1e-9), $"at {tran.Time}");
                Assert.That(b.Value, Is.EqualTo(5.0 * current.Value).Within(1e-9), $"at {tran.Time}");
                Assert.That(f.Value, Is.EqualTo(5.0 * current.Value).Within(1e-9), $"at {tran.Time}");
                max = Math.Max(max, current.Value);
            }
            Assert.That(max, Is.GreaterThan(1.5));
        }
    }
}
