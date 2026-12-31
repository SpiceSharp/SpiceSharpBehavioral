using SpiceSharp.Behaviors;
using SpiceSharp.Components.Distributed;
using SpiceSharp.Entities;
using SpiceSharp.Simulations;
using SpiceSharp.Simulations.IntegrationMethods;
using System;

namespace SpiceSharp.Components.LaplaceBehaviors
{
    /// <summary>
    /// Time-dependent behavior for Laplace-based components.
    /// </summary>
    /// <remarks>
    /// The delay is applied to the output of the transfer function rather than to its input. This is
    /// equivalent, but it avoids taking derivatives of an interpolated signal.
    /// </remarks>
    public abstract class Time : Behavior, IBiasingBehavior, ITimeBehavior, IAcceptBehavior
    {
        /// <summary>
        /// The relative change in slope of the input that is considered to be a corner.
        /// </summary>
        private const double _cornerTolerance = 0.1;

        /// <summary>
        /// The relative and absolute change of the input that is considered to be numerical noise.
        /// </summary>
        private const double _noiseTolerance = 1e-12;

        private readonly Parameters _bp;
        private readonly IDerivative[] _dNumerator, _dDenominator;
        private readonly ITimeSimulationState _state;
        private readonly IIntegrationMethod _method;

        // The output without delay, or null if there is no delay
        private readonly DelayedSignal _output;
        private readonly double[] _probedOutput = new double[1];

        // The last accepted input, used to find corners that need to be repeated after the delay
        private double _lastTime, _lastInput, _lastStep, _lastSlope;
        private bool _wasBreak;

        /// <summary>
        /// Gets the input value.
        /// </summary>
        protected abstract double Input { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="Time"/> class.
        /// </summary>
        /// <param name="context">The binding context.</param>
        public Time(IBindingContext context)
            : base(context)
        {
            _bp = context.GetParameterSet<Parameters>();

            // Create derivatives for the numerator and denominator
            _state = context.GetState<ITimeSimulationState>();
            _method = context.GetState<IIntegrationMethod>();
            if (_bp.Numerator.Length > 1)
            {
                _dNumerator = new IDerivative[_bp.Numerator.Length - 1];
                for (int i = 0; i < _dNumerator.Length; i++)
                    _dNumerator[i] = _method.CreateDerivative();
            }
            else
                _dNumerator = null;
            if (_bp.Denominator.Length > 1)
            {
                _dDenominator = new IDerivative[_bp.Denominator.Length - 1];
                for (int i = 0; i < _dDenominator.Length; i++)
                    _dDenominator[i] = _method.CreateDerivative();
            }
            else
                _dDenominator = null;
            if (_bp.Delay > 0)
                _output = new DelayedSignal(1, _bp.Delay);
        }

        /// <inheritdoc/>
        public void InitializeStates()
        {
            if (_dNumerator != null)
                _dNumerator[0].Value = Input;
            if (_dDenominator != null)
                _dDenominator[0].Value = Input / _bp.Denominator[0] * _bp.Numerator[0];
            if (_output != null)
            {
                // The output is assumed to be constant before t = 0
                _output.Clear();
                SetProbedOutput(Input / _bp.Denominator[0] * _bp.Numerator[0]);
                _wasBreak = false;
            }
        }

        /// <inheritdoc/>
        void IAcceptBehavior.Probe()
        {
            // The history only starts after the operating point, see InitializeStates()
            if (_output == null || _method.Time.Equals(0.0))
                return;

            // Interpolate linearly close to a breakpoint, as other methods would use points on both
            // sides of a corner. Also do this if the delay is shorter than the timestep: SpiceSharp
            // before 3.3 only calculates the derivative to the input for linear interpolation.
            bool linear = _wasBreak || _method.Time - _output.Delay > _output.GetTime(1);
            if (_method is IBreakpointMethod method)
                linear |= method.Break;

            // The output at the probed timepoint is included using the derivative. SpiceSharp before
            // 3.3 also adds the last value that was set, so make sure that it doesn't contribute.
            SetProbedOutput(0.0);
            _output.Probe(_method.Time, linear);
        }

        /// <inheritdoc/>
        void IAcceptBehavior.Accept()
        {
            if (_output == null)
                return;
            if (_method is IBreakpointMethod method)
                RepeatBreakpoint(method);
            _output.AcceptProbedValues();
        }

        /// <summary>
        /// Adds a breakpoint after the delay if the input had a corner at the previous timepoint.
        /// </summary>
        /// <param name="method">The integration method.</param>
        private void RepeatBreakpoint(IBreakpointMethod method)
        {
            double time = method.Time;
            double input = Input;
            double step = double.PositiveInfinity, slope = 0.0;
            if (time > 0.0)
            {
                step = time - _lastTime;
                slope = (input - _lastInput) / step;
            }

            // Breakpoints of unrelated signals are not repeated. Otherwise they would keep repeating
            // forever if the source is part of a feedback loop.
            if (_wasBreak)
            {
                double noise = _noiseTolerance * (1.0 + Math.Max(Math.Abs(input), Math.Abs(_lastInput)));
                double tolerance = _cornerTolerance * Math.Max(Math.Abs(slope), Math.Abs(_lastSlope))
                    + noise / Math.Min(step, _lastStep);
                double breakpoint = _lastTime + _output.Delay;
                if (Math.Abs(slope - _lastSlope) > tolerance && breakpoint > time)
                    method.Breakpoints.SetBreakpoint(breakpoint);
            }

            _lastTime = time;
            _lastInput = input;
            _lastStep = step;
            _lastSlope = slope;
            _wasBreak = method.Break;
        }

        /// <summary>
        /// Sets the output without delay for the timepoint that is being solved.
        /// </summary>
        /// <param name="value">The value.</param>
        private void SetProbedOutput(double value)
        {
            _probedOutput[0] = value;
            _output.SetProbedValues(_probedOutput);
        }

        /// <summary>
        /// Loads the Jacobian and right-hand side vector.
        /// </summary>
        /// <param name="dydu">The derivative of the output with respect to the input.</param>
        /// <param name="fy">The value of the output.</param>
        protected abstract void Load(double dydu, double fy);

        /// <inheritdoc/>
        void IBiasingBehavior.Load()
        {
            double du, dy, fu, fy;
            if (_state.UseDc)
            {
                du = _bp.Numerator[0] / _bp.Denominator[0];
                Load(du, du * Input);
                return;
            }

            du = _bp.Numerator[0];
            fu = _bp.Numerator[0] * Input;
            if (_dNumerator != null)
            {
                // There are derivatives
                _dNumerator[0].Value = Input;
                _dNumerator[0].Derive();
                double g = _method.Slope; // Jacobian for derivative in time
                du += _bp.Numerator[1] * g;
                fu += _bp.Numerator[1] * _dNumerator[0].Derivative;

                for (int i = 1; i < _dNumerator.Length; i++)
                {
                    _dNumerator[i].Value = _dNumerator[i - 1].Derivative;
                    _dNumerator[i].Derive();
                    g *= _method.Slope;
                    du += _bp.Numerator[i + 1] * g;
                    fu += _bp.Numerator[i + 1] * _dNumerator[i].Derivative;
                }
            }

            // The denominator is a bit less straight-forward
            // We need the derivative of the output, but the output
            // is solved by the solver. We need to assume that the
            // output Y = dy*y + b(y_previous)
            // "a" can be calculated relatively easily.
            // The second term is independent of the solution, but to
            // get it, we need a "fake" solution.
            // Unfortunately, this also means we need to derive twice,
            // once for the "fake" solution, and once for the "real"
            // solution.
            dy = _bp.Denominator[0];
            double b = 0.0;
            if (_dDenominator != null)
            {
                // There are derivatives
                double fake_solution = _dDenominator[0].GetPreviousValue(1);
                _dDenominator[0].Value = fake_solution;
                _dDenominator[0].Derive();
                double g = _method.Slope; // Jacobian for derivative in time
                dy += _bp.Denominator[1] * g;
                b += _bp.Denominator[1] * (_dDenominator[0].Derivative - g * fake_solution);
                for (int i = 1; i < _dDenominator.Length; i++)
                {
                    _dDenominator[i].Value = _dDenominator[i - 1].Derivative;
                    _dDenominator[i].Derive();
                    g *= _method.Slope;
                    dy += _bp.Denominator[i + 1] * g;
                    b += _bp.Denominator[i + 1] * (_dDenominator[i].Derivative - g * fake_solution);
                }
            }

            // We should now be able to calculate the actual output
            fy = (fu - b) / dy;

            // Update the actual derivatives and stuff
            if (_dDenominator != null)
            {
                _dDenominator[0].Value = fy;
                _dDenominator[0].Derive();
                for (int i = 1; i < _dDenominator.Length; i++)
                {
                    _dDenominator[i].Value = _dDenominator[i - 1].Derivative;
                    _dDenominator[i].Derive();
                }
            }

            // Apply to jacobian and rhs-vector
            du /= dy;
            if (_output != null)
            {
                // Only depends on the current output if the delay is shorter than the timestep
                SetProbedOutput(fy);
                du *= _output.InputDerivative;
                fy = _output.InputDerivative * fy + _output.Values[0];
            }
            Load(du, fy);
        }
    }
}
