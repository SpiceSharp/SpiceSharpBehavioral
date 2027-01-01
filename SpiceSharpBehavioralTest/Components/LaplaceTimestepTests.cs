using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Entities;
using SpiceSharp.Simulations;
using SpiceSharp.Simulations.IntegrationMethods;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SpiceSharpBehavioralTest.Components
{
    /// <summary>
    /// Tests for the timestep and accuracy of Laplace sources if the input has corners.
    /// </summary>
    [TestFixture]
    public class LaplaceTimestepTests
    {
        public enum Method
        {
            Trapezoidal,
            Gear,
            FixedEuler,
            FixedTrapezoidal
        }

        private const double _rise = 1e-9, _start = 1e-6, _width = 3e-6;

        private static VoltageSource CreatePulse()
            => new("V1", "in", "0", new Pulse(0, 1, _start, _rise, _rise, _width, 1));

        private static LaplaceVoltageControlledVoltageSource CreateFilter(double[] numerator, double[] denominator, double delay = 0.0)
            => new("E1", "out", "0", "in", "0", numerator, denominator, delay);

        private static List<(double Time, double Value)> Simulate(Transient tran, params IEntity[] entities)
        {
            var output = new RealVoltageExport(tran, "out");
            var result = new List<(double, double)>();
            foreach (int _ in tran.Run(new Circuit(entities), Transient.ExportTransient))
            {
                result.Add((tran.Time, output.Value));
                Assert.That(result, Has.Count.LessThan(20000), "The timestep collapsed");
            }
            return result;
        }

        /// <summary>
        /// Calculates the response to the pulse from the integral of the step response.
        /// </summary>
        private static double PulseResponse(Func<double, double> rampResponse, double time)
        {
            double Ramp(double t) => t > 0.0 ? rampResponse(t) : 0.0;
            double t = time - _start;
            return (Ramp(t) - Ramp(t - _rise) - Ramp(t - _rise - _width) + Ramp(t - 2.0 * _rise - _width)) / _rise;
        }

        /// <summary>
        /// Creates a high-pass filter with a gain of 1 for high frequencies.
        /// </summary>
        private static LaplaceVoltageControlledVoltageSource CreateHighPass(int order, double delay = 0.0)
            => order switch
            {
                // Time constants of 1us, except for the second one of the second-order filter, which is 2us
                1 => CreateFilter(new[] { 0.0, 1.0e-6 }, new[] { 1.0, 1.0e-6 }, delay),
                2 => CreateFilter(new[] { 0.0, 0.0, 2.0e-12 }, new[] { 1.0, 3.0e-6, 2.0e-12 }, delay),
                3 => CreateFilter(new[] { 0.0, 0.0, 0.0, 1.0e-18 }, new[] { 1.0, 3.0e-6, 3.0e-12, 1.0e-18 }, delay),
                _ => throw new ArgumentOutOfRangeException(nameof(order))
            };

        /// <summary>
        /// Calculates the integral of the step response of the filters of <see cref="CreateHighPass"/>.
        /// </summary>
        private static double HighPassRamp(int order, double time)
        {
            double t = time / 1e-6;
            return 1e-6 * order switch
            {
                1 => 1.0 - Math.Exp(-t),
                2 => 2.0 * (Math.Exp(-0.5 * t) - Math.Exp(-t)),
                3 => (t - 0.5 * t * t) * Math.Exp(-t),
                _ => throw new ArgumentOutOfRangeException(nameof(order))
            };
        }

        [Test]
        public void When_HighPassPulse_Expect_Reference([Values(1, 2, 3)] int order, [Values] Method method)
        {
            TimeParameters parameters = method switch
            {
                Method.Trapezoidal => new Trapezoidal { InitialStep = 1e-8, StopTime = 1e-5, MaxStep = 5e-8 },
                Method.Gear => new Gear { InitialStep = 1e-8, StopTime = 1e-5, MaxStep = 5e-8 },
                Method.FixedEuler => new FixedEuler { Step = 1e-9, StopTime = 1e-5 },
                Method.FixedTrapezoidal => new FixedTrapezoidal { Step = 1e-9, StopTime = 1e-5 },
                _ => throw new ArgumentOutOfRangeException(nameof(method))
            };
            var points = Simulate(new Transient("tran", parameters), CreatePulse(),
                CreateHighPass(order));

            foreach (var (time, value) in points)
            {
                double expected = PulseResponse(t => HighPassRamp(order, t), time);
                Assert.That(value, Is.EqualTo(expected).Within(5e-3), $"at {time}");
            }
            Assert.That(points.Max(p => p.Value), Is.GreaterThan(0.99));
        }

        [Test]
        public void When_HighPassPulseDefaultTimestep_Expect_FewPoints([Values(1, 2, 3)] int order)
        {
            var points = Simulate(new Transient("tran", 1e-7, 1e-5), CreatePulse(),
                CreateHighPass(order));
            Assert.That(points, Has.Count.LessThan(500));
            foreach (var (time, value) in points)
            {
                double expected = PulseResponse(t => HighPassRamp(order, t), time);
                Assert.That(value, Is.EqualTo(expected).Within(2e-2), $"at {time}");
            }
        }

        [Test]
        public void When_HighPassPulseDelayed_Expect_Reference()
        {
            double delay = 2.5e-6;
            var points = Simulate(new Transient("tran", 1e-8, 1e-5, 2e-8), CreatePulse(),
                CreateHighPass(2, delay));
            foreach (var (time, value) in points)
                Assert.That(value, Is.EqualTo(PulseResponse(t => HighPassRamp(2, t), time - delay)).Within(5e-3), $"at {time}");
        }

        [Test]
        public void When_SettledFilter_Expect_FewPoints([Values(1, 2, 3)] int order)
        {
            // The derivatives in the filter only contain numerical noise at the end
            var points = Simulate(new Transient("tran", 1e-7, 1e-3), CreatePulse(),
                CreateHighPass(order));
            Assert.That(points, Has.Count.LessThan(1000));
            Assert.That(points[^1].Value, Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void When_OffsetInput_Expect_Steady([Values(2, 3)] int order)
        {
            // The filter should start from its operating point
            var numerator = order == 2 ? new[] { 3.0, 1.0e-6, 2.0e-12 } : new[] { 3.0, 1.0e-6, 2.0e-12, 1.0e-18 };
            var denominator = order == 2 ? new[] { 2.0, 3.0e-6, 2.0e-12 } : new[] { 2.0, 3.0e-6, 3.0e-12, 1.0e-18 };
            var points = Simulate(new Transient("tran", 1e-7, 1e-5), new VoltageSource("V1", "in", "0", 4.0),
                CreateFilter(numerator, denominator));
            foreach (var (time, value) in points)
                Assert.That(value, Is.EqualTo(6.0).Within(1e-9), $"at {time}");
        }

        [Test]
        public void When_ZeroLeadingCoefficients_Expect_NoEffect()
        {
            var expected = Simulate(new Transient("tran", 1e-7, 1e-5), CreatePulse(),
                CreateFilter(new[] { 0.0, 1e-6 }, new[] { 1.0, 1e-6 }));
            var actual = Simulate(new Transient("tran", 1e-7, 1e-5), CreatePulse(),
                CreateFilter(new[] { 0.0, 1e-6, 0.0, 0.0 }, new[] { 1.0, 1e-6, 0.0 }));
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void When_Differentiator_Expect_Reference()
        {
            // The numerator can have a higher order than the denominator
            var points = Simulate(new Transient("tran", 1e-8, 2e-5, 2e-8), new VoltageSource("V1", "in", "0", new Sine(0, 1, 1e5)),
                CreateFilter(new[] { 0.0, 1e-6 }, new[] { 1.0 }));
            double omega = 2.0 * Math.PI * 1e5;
            foreach (var (time, value) in points.Where(p => p.Time > 1e-6))
                Assert.That(value, Is.EqualTo(omega * 1e-6 * Math.Cos(omega * time)).Within(1e-2), $"at {time}");
        }

        [Test]
        public void When_ImproperPulse_Expect_Reference()
        {
            // The ramp response of s^2 / (1 + s) is exp(-t) with a unit of 1us. This gives a peak of 1000
            // during the edges, so only the response outside of them is compared.
            var points = Simulate(new Transient("tran", 1e-8, 1e-5, 5e-8), CreatePulse(),
                CreateFilter(new[] { 0.0, 0.0, 1e-12 }, new[] { 1.0, 1e-6 }));
            foreach (var (time, value) in points)
            {
                double t = time - _start;
                if ((t > -_rise && t < 1.5 * _rise) || (t > _width && t < _width + 2.5 * _rise))
                    continue;
                double expected = PulseResponse(x => 1e-6 * Math.Exp(-x / 1e-6), time);
                Assert.That(value, Is.EqualTo(expected).Within(2e-2), $"at {time}");
            }
        }
    }
}
