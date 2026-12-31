using SpiceSharp.Algebra;
using SpiceSharp.Attributes;
using SpiceSharp.Components.BehavioralSources;
using SpiceSharp.Components.CommonBehaviors;
using SpiceSharp.Simulations;
using System.Numerics;

namespace SpiceSharp.Components.LaplaceVoltageControlledCurrentSourceBehaviors
{
    /// <summary>
    /// Frequency behavior for a <see cref="LaplaceVoltageControlledCurrentSource"/>.
    /// </summary>
    [GeneratedParameters]
    public partial class Frequency : LaplaceBehaviors.Frequency,
        ILinearCurrentBehavior
    {
        private readonly TwoPort<double> _dblVariables;
        private readonly ElementSet<double> _dblElements;
        private readonly TwoPort<Complex> _cplxVariables;
        private readonly ElementSet<Complex> _cplxElements;
        private double _dblDydu;
        private Complex _cplxDydu;

        /// <summary>
        /// Gets the current.
        /// </summary>
        /// <value>
        /// The current.
        /// </value>
        [ParameterName("i"), ParameterName("c"), ParameterInfo("Instantaneous current", Units = "A")]
        public double Current => _dblDydu * (_dblVariables.Left.Positive.Value - _dblVariables.Left.Negative.Value);

        /// <summary>
        /// Gets the complex current.
        /// </summary>
        /// <value>
        /// The complex current.
        /// </value>
        [ParameterName("i"), ParameterName("i_c"), ParameterInfo("The complex current", Units = "A")]
        public Complex ComplexCurrent => _cplxDydu * (_cplxVariables.Left.Positive.Value - _cplxVariables.Left.Negative.Value);

        /// <inheritdoc/>
        LinearCurrent ILinearCurrentBehavior.LinearCurrent => new(null,
            (_cplxVariables.Left.Positive, () => GetTransfer()),
            (_cplxVariables.Left.Negative, () => -GetTransfer()));

        /// <summary>
        /// Initializes a new instance of the <see cref="Frequency"/> class.
        /// </summary>
        /// <param name="context">The binding context.</param>
        public Frequency(IComponentBindingContext context)
            : base(context)
        {
            context.ThrowIfNull(nameof(context));
            context.Nodes.CheckNodes(LaplaceVoltageControlledVoltageSource.PinCount);

            var bstate = context.GetState<IBiasingSimulationState>();
            _dblVariables = new TwoPort<double>(bstate, context);
            var pos = bstate.Map[_dblVariables.Right.Positive];
            var neg = bstate.Map[_dblVariables.Right.Negative];
            var contPos = bstate.Map[_dblVariables.Left.Positive];
            var contNeg = bstate.Map[_dblVariables.Left.Negative];
            _dblElements = new ElementSet<double>(bstate.Solver, new[] {
                new MatrixLocation(pos, contPos),
                new MatrixLocation(pos, contNeg),
                new MatrixLocation(neg, contPos),
                new MatrixLocation(neg, contNeg)
            });

            var cstate = context.GetState<IComplexSimulationState>();
            _cplxVariables = new TwoPort<Complex>(cstate, context);
            pos = cstate.Map[_cplxVariables.Right.Positive];
            neg = cstate.Map[_cplxVariables.Right.Negative];
            contPos = cstate.Map[_cplxVariables.Left.Positive];
            contNeg = cstate.Map[_cplxVariables.Left.Negative];
            _cplxElements = new ElementSet<Complex>(cstate.Solver, new[] {
                new MatrixLocation(pos, contPos),
                new MatrixLocation(pos, contNeg),
                new MatrixLocation(neg, contPos),
                new MatrixLocation(neg, contNeg)
            });
        }

        /// <inheritdoc/>
        protected override void Load(Complex dydu)
        {
            _cplxDydu = dydu;
            _cplxElements.Add(dydu, -dydu, -dydu, dydu);
        }

        /// <inheritdoc/>
        protected override void Load(double dydu)
        {
            _dblDydu = dydu;
            _dblElements.Add(dydu, -dydu, -dydu, dydu);
        }
    }
}
