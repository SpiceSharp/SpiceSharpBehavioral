using NUnit.Framework;
using SpiceSharp;
using SpiceSharp.Components;
using SpiceSharp.Simulations;
using System;
using System.Numerics;

namespace SpiceSharpBehavioralTest.Components
{
    [TestFixture]
    public class BehavioralResistorTests
    {
        [Test]
        public void When_ComplexResistor_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "2", "0", 0.5),
                new VoltageSource("V2", "1", "0", 10),
                new BehavioralResistor("RSwitch", "1", "0", "v(2, 0) >= 1 ? 10 : (v(2, 0) <= 0 ? 1000000 : (exp(8.05904782547916 + 3 * -11.5129254649702 * (v(2, 0)-0.5)/(2*1) - 2 * -11.5129254649702 * pow(v(2, 0)-0.5, 3)/(pow(1,3)))))"));
            var op = new OP("Voltage switch simulation");
            var refExport = new RealCurrentExport(op, "V2");

            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(refExport.Value, Is.EqualTo(-0.00316228).Within(1e-8));
            }
        }

        [Test]
        public void When_SimpleResistor_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 0.0),
                new Resistor("R1", "in", "out", 1e3),
                new BehavioralResistor("R2", "out", "0", "1k"));
            var dc = new DC("DC", "V1", -5, 5, 0.5);

            // Check power
            var refPower = new RealPropertyExport(dc, "R1", "p");
            var actPower = new RealPropertyExport(dc, "R2", "p");

            foreach (int _ in dc.Run(ckt, DC.ExportSweep))
            {
                var input = dc.GetCurrentSweepValue()[0];
                var output = dc.GetVoltage("out");
                Assert.That(output * 2, Is.EqualTo(input).Within(1e-9));
                Assert.That(actPower.Value, Is.EqualTo(refPower.Value).Within(1e-9));
            }
        }

        [Test]
        public void When_SimpleResistorFrequency_Expect_References()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new Resistor("R1", "in", "out", 1e3),
                new BehavioralResistor("R2", "out", "0", "1k"));
            var ac = new AC("ac", new DecadeSweep(1, 1e3, 2));

            // Both resistors have the same voltage and current
            var refVoltage = new ComplexPropertyExport(ac, "R1", "v");
            var actVoltage = new ComplexPropertyExport(ac, "R2", "v");
            var refCurrent = new ComplexPropertyExport(ac, "R1", "i");
            var actCurrent = new ComplexPropertyExport(ac, "R2", "i");
            var refPower = new ComplexPropertyExport(ac, "R1", "p");
            var actPower = new ComplexPropertyExport(ac, "R2", "p");

            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                Assert.That(actVoltage.Value.Real, Is.EqualTo(0.5).Within(1e-9));
                Assert.That((actVoltage.Value - refVoltage.Value).Magnitude, Is.LessThan(1e-9));
                Assert.That((actCurrent.Value - refCurrent.Value).Magnitude, Is.LessThan(1e-12));
                Assert.That(actPower.Value.Real, Is.EqualTo(0.25e-3).Within(1e-12));
                Assert.That((actPower.Value - refPower.Value).Magnitude, Is.LessThan(1e-12));

                var output = ac.GetComplexVoltage("out");
                Assert.That(output.Real, Is.EqualTo(0.5).Within(1e-9));
                Assert.That(output.Imaginary, Is.EqualTo(0.0).Within(1e-9));
            }
        }

        [Test]
        public void When_FrequencyDependentResistor_Expect_Reference()
        {
            // The slope of ddt(x) is s in AC, so this behaves like 1 Ohm in series with 1mH
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 0.0).SetParameter("acmag", 1.0),
                new Resistor("R1", "in", "out", 1.0),
                new BehavioralResistor("R2", "out", "0", "1+ddt_slope(1m)"));
            var ac = new AC("ac", new DecadeSweep(1, 1e3, 2));

            foreach (int _ in ac.Run(ckt, AC.ExportSmallSignal))
            {
                var impedance = new Complex(1.0, ac.Frequency * 2.0 * Math.PI * 1e-3);
                var expected = impedance / (1.0 + impedance);
                var output = ac.GetComplexVoltage("out");
                Assert.That(output.Real, Is.EqualTo(expected.Real).Within(1e-9));
                Assert.That(output.Imaginary, Is.EqualTo(expected.Imaginary).Within(1e-9));
            }
        }

        [Test]
        public void When_ZeroDerivative_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "OUT", "0", 10),
                new BehavioralResistor("R1", "OUT", "0", "V(OUT,0)"));

            var op = new OP("op");
            var refExport = new RealCurrentExport(op, "V1");

            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(op.GetVoltage("OUT"), Is.EqualTo(10.0).Within(1e-12));
                Assert.That(refExport.Value, Is.EqualTo(-1.0).Within(1e-12));
            }
        }

        [Test]
        public void When_If_Expect_Reference()
        {
            var ckt = new Circuit(
                new VoltageSource("V1", "2", "0", 0.5),
                new VoltageSource("V2", "1", "0", 10),
                new BehavioralResistor("RSwitch", "1", "0", "IF(v(2, 0) >= 1, 10, (v(2, 0) <= 0 ? 1000000 : (exp(8.05904782547916 + 3 * -11.5129254649702 * (v(2, 0)-0.5)/(2*1) - 2 * -11.5129254649702 * pow(v(2, 0)-0.5, 3)/(pow(1,3))))))")
                );
            var op = new OP("Voltage switch simulation");
            var refExport = new RealCurrentExport(op, "V2");

            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
            {
                Assert.That(refExport.Value, Is.EqualTo(-0.00316228).Within(1e-8));
            }
        }

        [Test]
        public void When_OnlyDCPath_Expect_NoValidationError()
        {
            // The capacitor doesn't conduct in DC, so only the resistor gives "out" a DC path to ground
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 2.0),
                new BehavioralResistor("R1", "in", "out", "1k"),
                new Capacitor("C1", "out", "0", 1e-9));
            var op = new OP("op");

            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
                Assert.That(op.GetVoltage("out"), Is.EqualTo(2.0).Within(1e-9));
        }

        [Test]
        public void When_CurrentSourceLoad_Expect_NoValidationError()
        {
            // A current source doesn't give "out" a DC path to ground either
            var ckt = new Circuit(
                new CurrentSource("I1", "0", "out", 1e-3),
                new BehavioralResistor("R1", "out", "0", "1k"));
            var op = new OP("op");

            foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint))
                Assert.That(op.GetVoltage("out"), Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void When_ControlNodeFloating_Expect_ValidationError()
        {
            // The resistor only conducts between its own nodes, and not to the nodes in its expression
            var ckt = new Circuit(
                new VoltageSource("V1", "in", "0", 2.0),
                new BehavioralResistor("R1", "in", "0", "1k+V(ctrl)"),
                new Capacitor("C1", "ctrl", "0", 1e-9));
            var op = new OP("op");

            Assert.Throws<ValidationFailedException>(() =>
            {
                foreach (int _ in op.Run(ckt, OP.ExportOperatingPoint)) { }
            });
        }
    }
}
