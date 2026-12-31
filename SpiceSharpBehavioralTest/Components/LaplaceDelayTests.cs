using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Entities;
using SpiceSharp.Simulations;
using SpiceSharp.Simulations.IntegrationMethods;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Components
{
    /// <summary>
    /// Tests for the delay of all Laplace sources.
    /// </summary>
    [TestFixture]
    public class LaplaceDelayTests
    {
        public enum Source
        {
            VoltageControlledVoltage,
            VoltageControlledCurrent,
            CurrentControlledVoltage,
            CurrentControlledCurrent
        }

        /// <summary>
        /// Creates a circuit where V(out) is the transfer function applied to the input voltage.
        /// </summary>
        private static Circuit CreateCircuit(Source source, IEntity input, double[] numerator, double[] denominator, double delay)
        {
            // V(in) is also the current through V2
            var ckt = new Circuit(
                input,
                new Resistor("R1", "in", "x", 1.0),
                new VoltageSource("V2", "x", "0", 0.0),
                new Resistor("R2", "out", "0", 1.0));
            ckt.Add(source switch
            {
                Source.VoltageControlledVoltage => new LaplaceVoltageControlledVoltageSource("X1", "out", "0", "in", "0", numerator, denominator, delay),
                Source.VoltageControlledCurrent => new LaplaceVoltageControlledCurrentSource("X1", "0", "out", "in", "0", numerator, denominator, delay),
                Source.CurrentControlledVoltage => new LaplaceCurrentControlledVoltageSource("X1", "out", "0", "V2", numerator, denominator, delay),
                Source.CurrentControlledCurrent => (IEntity)new LaplaceCurrentControlledCurrentSource("X1", "0", "out", "V2", numerator, denominator, delay),
                _ => throw new ArgumentOutOfRangeException(nameof(source))
            });
            return ckt;
        }

        private static List<(double Time, double Value)> Simulate(Transient tran, Circuit ckt)
        {
            var output = new RealVoltageExport(tran, "out");
            var result = new List<(double, double)>();
            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
                result.Add((tran.Time, output.Value));
            return result;
        }

        [Test]
        public void When_OperatingPoint_Expect_NoEffect([Values] Source source)
        {
            var ckt = CreateCircuit(source, new VoltageSource("V1", "in", "0", 2.0), new[] { 3.0 }, new[] { 1.0, 1e-6 }, 1e-6);
            var op = new OP("op");
            var output = new RealVoltageExport(op, "out");
            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
                Assert.That(output.Value, Is.EqualTo(6.0).Within(1e-9));
        }

        [Test]
        public void When_AC_Expect_Reference([Values] Source source)
        {
            double delay = 1e-6;
            var ckt = CreateCircuit(source, new VoltageSource("V1", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new[] { 1.0, 3e-6 }, new[] { 1.0, 1e-6 }, delay);
            var ac = new AC("ac", new DecadeSweep(1e3, 1e7, 5));
            var output = new ComplexVoltageExport(ac, "out");
            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                var s = new Complex(0.0, 2.0 * Math.PI * ac.Frequency);
                var expected = (1.0 + 3e-6 * s) / (1.0 + 1e-6 * s) * Complex.Exp(-s * delay);
                Assert.That((output.Value - expected).Magnitude, Is.LessThan(1e-9));
            }
        }

        [Test]
        public void When_TransientSine_Expect_Reference([Values] Source source)
        {
            // The delay is a quarter of a period, and the output is constant until then
            // Linear interpolation between timepoints has an error up to 2 * (omega * 1e-7)^2 / 8 = 9.9e-4
            double delay = 2.5e-6, omega = 2.0 * Math.PI * 1e5;
            var ckt = CreateCircuit(source, new VoltageSource("V1", "in", "0", new Sine(0.5, 1, 1e5)),
                new[] { 2.0 }, new[] { 1.0 }, delay);
            foreach (var (time, value) in Simulate(new Transient("tran", 1e-7, 2e-5, 1e-7), ckt))
            {
                double expected = 2.0 * (0.5 + Math.Sin(omega * Math.Max(time - delay, 0.0)));
                Assert.That(value, Is.EqualTo(expected).Within(1e-3), $"at {time}");
            }
        }

        [Test]
        public void When_DelayShorterThanTimestep_Expect_Reference([Values] Source source)
        {
            // Ignoring the delay would give an error up to 0.013
            double delay = 2e-8, omega = 2.0 * Math.PI * 1e5;
            var ckt = CreateCircuit(source, new VoltageSource("V1", "in", "0", new Sine(0, 1, 1e5)),
                new[] { 1.0 }, new[] { 1.0 }, delay);
            foreach (var (time, value) in Simulate(new Transient("tran", 1e-7, 2e-5, 1e-7), ckt))
            {
                double expected = Math.Sin(omega * Math.Max(time - delay, 0.0));
                Assert.That(value, Is.EqualTo(expected).Within(1e-3), $"at {time}");
            }
        }

        [TestCase(2.5e-6)]
        [TestCase(2e-8)]
        public void When_MethodWithoutBreakpoints_Expect_Reference(double delay)
        {
            double omega = 2.0 * Math.PI * 1e5;
            var ckt = CreateCircuit(Source.VoltageControlledVoltage, new VoltageSource("V1", "in", "0", new Sine(0, 1, 1e5)),
                new[] { 1.0 }, new[] { 1.0 }, delay);
            var tran = new Transient("tran", new FixedEuler { Step = 1e-7, StopTime = 2e-5 });
            foreach (var (time, value) in Simulate(tran, ckt))
            {
                double expected = Math.Sin(omega * Math.Max(time - delay, 0.0));
                Assert.That(value, Is.EqualTo(expected).Within(1e-3), $"at {time}");
            }
        }

        [TestCase(new[] { 1.0 }, TestName = "When_TransientLowPass_Expect_DelayedInput")]
        [TestCase(new[] { 0.0, 1e-6 }, TestName = "When_TransientHighPass_Expect_DelayedInput")]
        public void When_TransientFilter_Expect_DelayedInput(double[] numerator)
        {
            // Delaying the output should be the same as delaying the input
            double delay = 2.5e-6;
            var denominator = new[] { 1.0, 1e-6 };
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", new Pulse(0, 1, 1e-6, 1e-8, 1e-8, 2e-6, 6e-6)),
                new VoltageSource("V2", "ind", "0", new Pulse(0, 1, 1e-6 + delay, 1e-8, 1e-8, 2e-6, 6e-6)),
                new LaplaceVoltageControlledVoltageSource("E1", "act", "0", "in", "0", numerator, denominator, delay),
                new LaplaceVoltageControlledVoltageSource("E2", "ref", "0", "ind", "0", numerator, denominator));

            var tran = new Transient("tran", 1e-8, 1.5e-5, 5e-8);
            var actual = new RealVoltageExport(tran, "act");
            var reference = new RealVoltageExport(tran, "ref");
            double max = 0.0;
            foreach (int _ in tran.Run(ckt, Transient.ExportTransient))
            {
                Assert.That(actual.Value, Is.EqualTo(reference.Value).Within(2e-3), $"at {tran.Time}");
                max = Math.Max(max, actual.Value);
            }
            Assert.That(max, Is.GreaterThan(0.8));
        }

        [Test]
        public void When_TransientPulse_Expect_DelayedCorners([Values] Source source)
        {
            // Without breakpoints after the delay, the timestep would step over the short edges
            double delay = 5e-6;
            var ckt = CreateCircuit(source, new VoltageSource("V1", "in", "0", new Pulse(0, 1, 1e-6, 1e-9, 1e-9, 1e-6, 1e-3)),
                new[] { 1.0 }, new[] { 1.0 }, delay);
            var points = Simulate(new Transient("tran", 1e-7, 1e-5), ckt);
            foreach (var (corner, expected) in new[] { (1e-6, 0.0), (1.001e-6, 1.0), (2.001e-6, 1.0), (2.002e-6, 0.0) })
            {
                int index = points.FindIndex(p => Math.Abs(p.Time - corner - delay) < 1e-15);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"No timepoint at the delayed corner {corner}");
                Assert.That(points[index].Value, Is.EqualTo(expected).Within(1e-5));
            }
        }

        [Test]
        public void When_FeedbackLoop_Expect_Staircase()
        {
            // V(out) = V(in) + 0.5 * V(out) after a delay, so each step adds half of the previous one
            double delay = 1e-6;
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", new Pulse(0, 1, 0.5e-6, 1e-9, 1e-9, 1, 2)),
                new LaplaceVoltageControlledVoltageSource("E1", "out", "in", "out", "0", new[] { 0.5 }, new[] { 1.0 }, delay));
            var points = Simulate(new Transient("tran", 1e-8, 6e-6, 5e-8), ckt);
            Assert.That(points.Count, Is.LessThan(1000));
            foreach (var (time, value) in points)
            {
                double steps = (time - 0.5e-6) / delay;
                double fraction = steps - Math.Floor(steps);
                if (steps < 0 || fraction < 0.05 || fraction > 0.95)
                    continue;
                double expected = 2.0 - Math.Pow(0.5, Math.Floor(steps));
                Assert.That(value, Is.EqualTo(expected).Within(1e-6), $"at {time}");
            }
        }

        [TestCase(-1e-9)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void When_InvalidDelay_Expect_Exception(double delay)
        {
            Assert.That(() => new LaplaceVoltageControlledVoltageSource("E1", "out", "0", "in", "0", new[] { 1.0 }, new[] { 1.0 }, delay),
                Throws.InstanceOf<ArgumentException>());
        }
    }
}
