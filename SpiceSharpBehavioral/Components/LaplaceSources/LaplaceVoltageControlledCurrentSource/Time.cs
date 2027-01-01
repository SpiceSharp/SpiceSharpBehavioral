using SpiceSharp.Algebra;
using SpiceSharp.Attributes;
using SpiceSharp.Components.CommonBehaviors;
using SpiceSharp.Simulations;

namespace SpiceSharp.Components.LaplaceVoltageControlledCurrentSourceBehaviors
{
    /// <summary>
    /// Time behavior for a <see cref="LaplaceVoltageControlledVoltageSource"/>.
    /// </summary>
    [GeneratedParameters]
    public partial class Time : LaplaceBehaviors.Time
    {
        private readonly TwoPort<double> _variables;
        private readonly ElementSet<double> _elements;
        private double _dydu, _offset;

        /// <inheritdoc/>
        protected override double Input => _variables.Left.Positive.Value - _variables.Left.Negative.Value;

        /// <summary>
        /// Gets the current.
        /// </summary>
        /// <value>
        /// The current.
        /// </value>
        [ParameterName("i"), ParameterName("c"), ParameterInfo("Instantaneous current", Units = "A")]
        public double Current => _dydu * Input + _offset;

        /// <summary>
        /// Initializes a new instance of the <see cref="Time"/> class.
        /// </summary>
        /// <param name="context"></param>
        public Time(IComponentBindingContext context)
            : base(context)
        {
            context.ThrowIfNull(nameof(context));
            context.Nodes.CheckNodes(LaplaceVoltageControlledVoltageSource.PinCount);

            var state = context.GetState<IBiasingSimulationState>();
            _variables = new TwoPort<double>(state, context);
            var pos = state.Map[_variables.Right.Positive];
            var neg = state.Map[_variables.Right.Negative];
            var contPos = state.Map[_variables.Left.Positive];
            var contNeg = state.Map[_variables.Left.Negative];
            _elements = new ElementSet<double>(state.Solver, new[] {
                new MatrixLocation(pos, contPos),
                new MatrixLocation(pos, contNeg),
                new MatrixLocation(neg, contPos),
                new MatrixLocation(neg, contNeg)
            }, new[] { pos, neg });
        }

        /// <inheritdoc/>
        protected override void Load(double dydu, double fy)
        {
            fy -= dydu * Input;
            _dydu = dydu;
            _offset = fy;
            _elements.Add(dydu, -dydu, -dydu, dydu, -fy, fy);
        }
    }
}
