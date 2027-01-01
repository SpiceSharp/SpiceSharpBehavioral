using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Simulations;
using System;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Components
{
    [TestFixture]
    public class LaplaceVoltageControlledVoltageSourceTests
    {
        /// <summary>
        /// Creates an input that is either smooth or has corners.
        /// </summary>
        private static VoltageSource CreateInput(bool pulse)
            => new("V1", "in", "0", pulse ? new Pulse(0, 1, 1e-6, 1e-9, 1e-9, 2e-6, 5e-6) : (IWaveformDescription)new Sine(0, 1, 1e5));

        [Test]
        public void When_Static_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 1.0),
                new VoltageControlledVoltageSource("E1", "ref", "0", "in", "0", 2.0),
                new LaplaceVoltageControlledVoltageSource("E2", "act", "0", "in", "0", new[] { 2.0 }, new[] { 1.0 }));

            var op = new OP("op");
            var r = new RealVoltageExport(op, "ref");
            var a = new RealVoltageExport(op, "act");

            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(a.Value, Is.EqualTo(r.Value).Within(1e-12));
            }
        }

        [Test]
        public void When_TransientRC_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", new Pulse(0, 1, 1e-6, 1e-9, 1e-9, 1e-6, 2e-6)),
                new Resistor("R1", "in", "out", 1e3),
                new Capacitor("C1", "out", "0", 1e-6),

                new LaplaceVoltageControlledVoltageSource("E1", "act", "0", "in", "0", new[] { 1.0 }, new[] { 1.0, 1.0e-3 }));

            var tran = new Transient("tran", 1e-7, 5e-6);
            var r = new RealVoltageExport(tran, "out");
            var a = new RealVoltageExport(tran, "act");

            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(a.Value, Is.EqualTo(r.Value).Within(1e-12));
            }
        }

        [Test]
        public void When_TransientCR_Expect_Reference()
        {
            // High-pass RC filter
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", new Pulse(0, 1, 1e-6, 1e-9, 1e-9, 1e-6, 2e-6)),
                new Capacitor("C1", "in", "out", 1e-6),
                new Resistor("R1", "out", "0", 1e3),

                new LaplaceVoltageControlledVoltageSource("E1", "act", "0", "in", "0", new[] { 0.0, 1.0e-3 }, new[] { 1.0, 1.0e-3 }));

            var tran = new Transient("tran", 1e-7, 5e-6);
            var r = new RealVoltageExport(tran, "out");
            var a = new RealVoltageExport(tran, "act");

            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(a.Value, Is.EqualTo(r.Value).Within(1e-12));
            }
        }

        [Test]
        public void When_TransientLC_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", new Pulse(0, 1, 1e-6, 1e-9, 1e-9, 1e-6, 2e-6)),
                new Inductor("L1", "in", "out", 1e-3),
                new Capacitor("C1", "out", "0", 1e-3),

                new LaplaceVoltageControlledVoltageSource("E1", "act", "0", "in", "0", new[] { 1.0 }, new[] { 1.0, 0.0, 1.0e-6 }));

            var tran = new Transient("tran", 1e-7, 5e-6);
            var r = new RealVoltageExport(tran, "out");
            var a = new RealVoltageExport(tran, "act");

            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(a.Value, Is.EqualTo(r.Value).Within(1e-12));
            }
        }

        [Test]
        public void When_TransientSecondOrderHighPass_Expect_Reference([Values] bool pulse)
        {
            // Two high-pass RC filters with time constants of 1us and 2us, separated by a buffer
            var ckt = new Circuit(
                CreateInput(pulse),
                new Capacitor("C1", "in", "x", 1e-9),
                new Resistor("R1", "x", "0", 1e3),
                new VoltageControlledVoltageSource("E1", "y", "0", "x", "0", 1.0),
                new Capacitor("C2", "y", "out", 2e-9),
                new Resistor("R2", "out", "0", 1e3),

                new LaplaceVoltageControlledVoltageSource("E2", "act", "0", "in", "0", new[] { 0.0, 0.0, 2.0e-12 }, new[] { 1.0, 3.0e-6, 2.0e-12 }));

            var tran = new Transient("tran", 1e-7, 10e-6);
            var r = new RealVoltageExport(tran, "out");
            var a = new RealVoltageExport(tran, "act");

            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(a.Value, Is.EqualTo(r.Value).Within(1e-12));
            }
        }

        [Test]
        public void When_TransientThirdOrderNumerator_Expect_Reference([Values] bool pulse)
        {
            // Three identical stages (1 + 2us*s) / (1 + 1us*s), so all coefficients of the numerator are used
            var num = new[] { 1.0, 2.0e-6 };
            var den = new[] { 1.0, 1.0e-6 };
            var ckt = new Circuit(
                CreateInput(pulse),
                new LaplaceVoltageControlledVoltageSource("E1", "x", "0", "in", "0", num, den),
                new LaplaceVoltageControlledVoltageSource("E2", "y", "0", "x", "0", num, den),
                new LaplaceVoltageControlledVoltageSource("E3", "out", "0", "y", "0", num, den),

                new LaplaceVoltageControlledVoltageSource("E4", "act", "0", "in", "0",
                    new[] { 1.0, 6.0e-6, 12.0e-12, 8.0e-18 },
                    new[] { 1.0, 3.0e-6, 3.0e-12, 1.0e-18 }));

            var tran = new Transient("tran", 1e-7, 10e-6);
            var r = new RealVoltageExport(tran, "out");
            var a = new RealVoltageExport(tran, "act");

            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(a.Value, Is.EqualTo(r.Value).Within(1e-12));
            }
        }

        [Test]
        public void When_ACRC_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new LaplaceVoltageControlledVoltageSource("E1", "act", "0", "in", "0", new[] { 1.0 }, new[] { 1.0, 1e-3 }));

            var ac = new AC("ac", new DecadeSweep(1.0, 1e6, 3));
            var a = new ComplexVoltageExport(ac, "act");

            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                var s = new Complex(0.0, ac.Frequency * 2 * Math.PI);
                var r = 1.0 / (1.0 + 1e-3 * s);
                Assert.That(a.Value.Real, Is.EqualTo(r.Real).Within(1e-20));
                Assert.That(a.Value.Imaginary, Is.EqualTo(r.Imaginary).Within(1e-20));
            }
        }
    }
}
