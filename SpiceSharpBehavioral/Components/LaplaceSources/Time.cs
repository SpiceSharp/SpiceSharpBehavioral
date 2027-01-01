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
    /// The input U is first divided by the denominator D(s). The states are X = U / D(s) and its
    /// derivatives, and the output is the sum of the states weighted by the numerator. The states are
    /// found by integrating the highest one instead of differentiating the input, because its higher
    /// derivatives jump if the input has corners, which would make the timestep collapse. Only a
    /// numerator with a higher order than the denominator still needs differentiation.
    ///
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

        // The number of states that are integrated, which is the order of the denominator
        private readonly int _order;

        // Item i has state i as its value, and state i + 1 as its derivative
        private readonly IDerivative[] _states;

        // For each state, the slope to the highest integrated state and the value if that one is 0
        private readonly double[] _slopes, _offsets;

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

            _state = context.GetState<ITimeSimulationState>();
            _method = context.GetState<IIntegrationMethod>();

            // If the order of the numerator is higher than that of the denominator, then the remaining
            // derivatives can't be integrated. They can jump, so they shouldn't limit the timestep.
            _order = GetOrder(_bp.Denominator);
            _states = new IDerivative[Math.Max(_order, GetOrder(_bp.Numerator))];
            for (int i = 0; i < _states.Length; i++)
                _states[i] = _method.CreateDerivative(i <= _order);
            _slopes = new double[_states.Length + 1];
            _offsets = new double[_states.Length + 1];
            if (_bp.Delay > 0)
                _output = new DelayedSignal(1, _bp.Delay);
        }

        /// <summary>
        /// Gets the order of a polynomial.
        /// </summary>
        /// <param name="coefficients">The coefficients, starting with the constant.</param>
        /// <returns>The order, ignoring the highest coefficients that are 0.</returns>
        private static int GetOrder(double[] coefficients)
        {
            int order = coefficients.Length - 1;
            while (order > 0 && coefficients[order].Equals(0.0))
                order--;
            return order;
        }

        /// <inheritdoc/>
        public void InitializeStates()
        {
            // All derivatives are 0 in the operating point
            for (int i = 0; i < _states.Length; i++)
                _states[i].Value = i == 0 ? Input / _bp.Denominator[0] : 0.0;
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
            double du, fy;
            if (_state.UseDc)
            {
                du = _bp.Numerator[0] / _bp.Denominator[0];
                Load(du, du * Input);
                return;
            }

            // Write the states as x[i] = slopes[i] * x[order] + offsets[i]. The integration method uses
            // x[i + 1] = g * x[i] + b(x_previous), where b can be found using any "fake" value of x[i].
            // Solving this for x[i] integrates x[i + 1]. Doing it the other way around would amplify
            // rounding errors for each derivative.
            double g = _method.Slope;
            _slopes[_order] = 1.0;
            _offsets[_order] = 0.0;
            double slope = _bp.Denominator[_order], offset = 0.0;
            for (int i = _order - 1; i >= 0; i--)
            {
                double previous = _states[i].GetPreviousValue(1);
                _states[i].Value = previous;
                _states[i].Derive();
                _slopes[i] = _slopes[i + 1] / g;
                _offsets[i] = previous + (_offsets[i + 1] - _states[i].Derivative) / g;
                slope += _bp.Denominator[i] * _slopes[i];
                offset += _bp.Denominator[i] * _offsets[i];
            }

            // The states weighted by the denominator add up to the input, which gives the highest state
            double highest = (Input - offset) / slope;

            // Update the states, and calculate the output by weighting them by the numerator
            du = 0.0;
            fy = 0.0;
            for (int i = 0; i <= _states.Length; i++)
            {
                double value;
                if (i <= _order)
                    value = _slopes[i] * highest + _offsets[i];
                else
                {
                    // Differentiate the previous state
                    value = _states[i - 1].Derivative;
                    _slopes[i] = _slopes[i - 1] * g;
                }
                if (i < _states.Length)
                {
                    _states[i].Value = value;
                    _states[i].Derive();
                }
                if (i < _bp.Numerator.Length)
                {
                    du += _bp.Numerator[i] * _slopes[i];
                    fy += _bp.Numerator[i] * value;
                }
            }

            // Apply to jacobian and rhs-vector
            du /= slope;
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
