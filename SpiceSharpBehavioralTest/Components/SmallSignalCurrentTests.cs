using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Entities;
using SpiceSharp.Simulations;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Components
{
    /// <summary>
    /// Tests I(...) in a small-signal analysis for components that don't have a branch current.
    /// </summary>
    [TestFixture]
    public class SmallSignalCurrentTests
    {
        private static readonly double[] _frequencies = { 0.0, 1.0, 1e3, 1e6 };

        /// <summary>
        /// Components "X" between the node "x" and the given node. The circuit has an input "in".
        /// </summary>
        private static IEnumerable<TestCaseData> Currents()
        {
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new CurrentSource("X", "x", n, 0.5).SetParameter("acmag", 2.0).SetParameter("acphase", 30.0),
                new Resistor("Rx", "in", "x", 10.0)
            })).SetArgDisplayNames("CurrentSource");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new Resistor("X", "x", n, 20.0),
                new Resistor("Rx", "in", "x", 10.0),
                new Capacitor("Cx", "x", "0", 1e-6)
            })).SetArgDisplayNames("Resistor");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new VoltageControlledCurrentSource("X", "x", n, "in", "0", 0.3),
                new Resistor("Rx", "in", "x", 10.0)
            })).SetArgDisplayNames("VoltageControlledCurrentSource");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new CurrentControlledCurrentSource("X", "x", n, "Vin", 0.3),
                new Resistor("Rx", "in", "x", 10.0),
                new Resistor("Rin", "in", "0", 1.0)
            })).SetArgDisplayNames("CurrentControlledCurrentSource");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new BehavioralCurrentSource("X", "x", n, "0.1*V(in)^2+0.2*V(x)"),
                new Resistor("Rx", "in", "x", 10.0),
                new Capacitor("Cx", "x", "0", 1e-6)
            })).SetArgDisplayNames("BehavioralCurrentSource");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                // Depends on the currents of other components without a branch
                new BehavioralCurrentSource("X", "x", n, "V(in)*I(X2)+0.5*I(I2)"),
                new BehavioralCurrentSource("X2", "x2", "0", "0.2*I(Rx)+ddt(1u*V(x))"),
                new Resistor("Rx2", "x2", "0", 1.0),
                new CurrentSource("I2", "x2", "0", 0.1).SetParameter("acmag", 0.3),
                new Resistor("Rx", "in", "x", 10.0)
            })).SetArgDisplayNames("Nested BehavioralCurrentSource");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new LaplaceVoltageControlledCurrentSource("X", "x", n, "in", "0", new[] { 0.3 }, new[] { 1.0, 1e-4 }),
                new Resistor("Rx", "in", "x", 10.0)
            })).SetArgDisplayNames("LaplaceVoltageControlledCurrentSource");
            yield return new TestCaseData((Func<string, IEntity[]>)(n => new IEntity[]
            {
                new LaplaceCurrentControlledCurrentSource("X", "x", n, "Vin", new[] { 0.3 }, new[] { 1.0, 1e-4 }),
                new Resistor("Rx", "in", "x", 10.0),
                new Resistor("Rin", "in", "0", 1.0)
            })).SetArgDisplayNames("LaplaceCurrentControlledCurrentSource");
        }

        /// <summary>
        /// Computes the small-signal voltages at "out" for a circuit that can use "X" and "Vsense", which have
        /// the same current.
        /// </summary>
        private static List<Complex> Simulate(Func<string, IEntity[]> current, params IEntity[] entities)
        {
            var ckt = new Circuit(new VoltageSource("Vin", "in", "0", 1.5).SetParameter("acmag", 1.0));
            foreach (var entity in entities)
                ckt.Add(entity);
            foreach (var entity in current("sense"))
                ckt.Add(entity);
            ckt.Add(new VoltageSource("Vsense", "sense", "0", 0.0));

            var ac = new AC("ac", _frequencies);
            var result = new List<Complex>();
            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
                result.Add(ac.GetComplexVoltage("out"));
            return result;
        }

        private static void AssertEqual(List<Complex> actual, List<Complex> expected)
        {
            Assert.That(actual, Has.Count.EqualTo(_frequencies.Length));
            double largest = 0.0;
            for (int i = 0; i < expected.Count; i++)
            {
                double tol = 1e-9 + 1e-6 * expected[i].Magnitude;
                Assert.That(actual[i].Real, Is.EqualTo(expected[i].Real).Within(tol));
                Assert.That(actual[i].Imaginary, Is.EqualTo(expected[i].Imaginary).Within(tol));
                largest = Math.Max(largest, expected[i].Magnitude);
            }

            // Make sure that the reference isn't trivial
            Assert.That(largest, Is.GreaterThan(1e-3));
        }

        [TestCaseSource(nameof(Currents))]
        public void When_VoltageSource_Expect_SensedCurrent(Func<string, IEntity[]> current)
        {
            List<Complex> Run(string name) => Simulate(current,
                new BehavioralVoltageSource("B1", "out", "0", $"3*I({name})+0.1*V(in)"));
            AssertEqual(Run("X"), Run("Vsense"));
        }

        [TestCaseSource(nameof(Currents))]
        public void When_CurrentSource_Expect_SensedCurrent(Func<string, IEntity[]> current)
        {
            List<Complex> Run(string name) => Simulate(current,
                new BehavioralCurrentSource("B1", "0", "out", $"3*I({name})+0.1*V(in)"),
                new Resistor("Rout", "out", "0", 2.0));
            AssertEqual(Run("X"), Run("Vsense"));
        }

        [TestCaseSource(nameof(Currents))]
        public void When_Resistor_Expect_SensedCurrent(Func<string, IEntity[]> current)
        {
            List<Complex> Run(string name) => Simulate(current,
                new BehavioralResistor("B1", "out", "0", $"10+3*I({name})"),
                new CurrentSource("Iout", "0", "out", 1.0));
            AssertEqual(Run("X"), Run("Vsense"));
        }

        [TestCaseSource(nameof(Currents))]
        public void When_Capacitor_Expect_SensedCurrent(Func<string, IEntity[]> current)
        {
            List<Complex> Run(string name) => Simulate(current,
                new BehavioralCapacitor("B1", "out", "0", $"1u*x+1u*I({name})"),
                new Resistor("Rout", "out", "0", 1e3));
            AssertEqual(Run("X"), Run("Vsense"));
        }

        [Test]
        public void When_IndependentSource_Expect_Gain()
        {
            var ckt = new Circuit(
                new CurrentSource("I1", "a", "0", 0.0).SetParameter("acmag", 2.0),
                new Resistor("R1", "a", "0", 1.0),
                new BehavioralVoltageSource("V1", "out", "0", "3*I(I1)"));
            AssertGain(ckt, 6.0);
        }

        [Test]
        public void When_BehavioralSource_Expect_Gain()
        {
            var ckt = new Circuit(
                new VoltageSource("Vin", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new BehavioralCurrentSource("B1", "a", "0", "2*V(in)"),
                new Resistor("R1", "a", "0", 1.0),
                new BehavioralVoltageSource("V1", "out", "0", "3*I(B1)"));
            AssertGain(ckt, 6.0);
        }

        [Test]
        public void When_Resistor_Expect_Gain()
        {
            var ckt = new Circuit(
                new VoltageSource("Vin", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new Resistor("R1", "in", "0", 0.5),
                new BehavioralVoltageSource("V1", "out", "0", "3*I(R1)"));
            AssertGain(ckt, 6.0);
        }

        private static void AssertGain(Circuit ckt, double expected)
        {
            var ac = new AC("ac", new[] { 1.0 });
            int count = 0;
            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                Assert.That(ac.GetComplexVoltage("out").Real, Is.EqualTo(expected).Within(1e-9));
                Assert.That(ac.GetComplexVoltage("out").Imaginary, Is.EqualTo(0.0).Within(1e-9));
                count++;
            }
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void When_ExportedCurrent_Expect_SensedCurrent()
        {
            // The exported current should include the part that doesn't depend on any variable
            var ckt = new Circuit(
                new VoltageSource("Vin", "in", "0", 1.0).SetParameter("acmag", 1.0),
                new CurrentSource("I1", "in", "0", 0.0).SetParameter("acmag", 2.0),
                new BehavioralCurrentSource("B1", "in", "sense", "3*I(I1)+V(in)"),
                new VoltageSource("Vsense", "sense", "0", 0.0));
            var ac = new AC("ac", new[] { 1.0 });
            var actual = new ComplexPropertyExport(ac, "B1", "i");
            var expected = new ComplexPropertyExport(ac, "Vsense", "i");
            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                Assert.That(actual.Value.Real, Is.EqualTo(7.0).Within(1e-9));
                Assert.That(expected.Value.Real, Is.EqualTo(7.0).Within(1e-9));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void When_Subcircuit_Expect_Gain(bool localSolver)
        {
            // The resistor and the source are only connected to pins
            var definition = new SubcircuitDefinition(new EntityCollection
            {
                new Resistor("R1", "a", "0", 0.5),
                new BehavioralCurrentSource("B1", "0", "b", "3*I(R1)")
            }, "a", "b");
            var ckt = new Circuit(
                new VoltageSource("Vin", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new Subcircuit("X1", definition, "in", "out").SetParameter("localsolver", localSolver),
                new Resistor("Rout", "out", "0", 1.0));
            AssertGain(ckt, 6.0);
        }

        [Test]
        public void When_UnlinkedCurrent_Expect_Warning()
        {
            // The small-signal current of a diode can't be described, which shouldn't go unnoticed
            var ckt = new Circuit(
                new VoltageSource("Vin", "in", "0", 0.6).SetParameter("acmag", 1.0),
                new DiodeModel("DM"),
                new Diode("D1", "in", "0", "DM"),
                new BehavioralVoltageSource("B1", "out", "0", "3*I(D1)"));
            var ac = new AC("ac", new[] { 1.0 });

            var messages = new List<string>();
            void Add(object sender, WarningEventArgs args) => messages.Add(args.Message);
            SpiceSharpWarning.WarningGenerated += Add;
            try
            {
                foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal)) { }
            }
            finally
            {
                SpiceSharpWarning.WarningGenerated -= Add;
            }
            string expected = string.Format(SpiceSharpBehavioral.Properties.Resources.UnlinkedSmallSignalCurrent, "D1", "B1");
            Assert.That(messages, Has.Exactly(1).EqualTo(expected));
        }

        [Test]
        public void When_Noise_Expect_SensedCurrent()
        {
            // The noise of R1 and R2 is amplified by the current of X
            List<double> Run(string name)
            {
                var ckt = new Circuit(
                    new VoltageSource("Vin", "in", "0", 1.0).SetParameter("acmag", 1.0),
                    new Resistor("R1", "in", "x", 1e3),
                    new Resistor("R2", "x", "0", 1e3),
                    new BehavioralCurrentSource("X", "in", "sense", "0.1*V(x)"),
                    new VoltageSource("Vsense", "sense", "0", 0.0),
                    new BehavioralCurrentSource("B1", "0", "out", $"3*I({name})"),
                    new Resistor("Rout", "out", "0", 1e3));
                var noise = new Noise("noise", "Vin", "out", new[] { 1.0, 1e3 });
                var export = new OutputNoiseDensityExport(noise);
                var result = new List<double>();
                foreach (int _ in noise.Run(ckt, Noise.ExportNoise))
                    result.Add(export.Value);
                return result;
            }

            var actual = Run("X");
            var expected = Run("Vsense");
            Assert.That(actual, Has.Count.EqualTo(2));
            for (int i = 0; i < expected.Count; i++)
                Assert.That(actual[i], Is.EqualTo(expected[i]).Within(1e-6 * expected[i]));
        }
    }
}
