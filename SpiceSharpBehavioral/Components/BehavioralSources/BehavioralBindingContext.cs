using SpiceSharp.Attributes;
using SpiceSharp.Behaviors;
using SpiceSharp.Components.CommonBehaviors;
using SpiceSharp.Simulations;
using SpiceSharpBehavioral;
using SpiceSharpBehavioral.Builders;
using SpiceSharpBehavioral.Builders.Functions;
using SpiceSharpBehavioral.Parsers.Nodes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

namespace SpiceSharp.Components.BehavioralSources
{
    /// <summary>
    /// A context for behavioral components.
    /// </summary>
    /// <seealso cref="ComponentBindingContext" />
    [BindingContextFor(typeof(BehavioralCapacitor))]
    [BindingContextFor(typeof(BehavioralResistor))]
    [BindingContextFor(typeof(BehavioralVoltageSource))]
    [BindingContextFor(typeof(BehavioralCurrentSource))]
    public class BehavioralBindingContext : ComponentBindingContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="BehavioralBindingContext" /> class.
        /// </summary>
        /// <param name="component">The component creating the behavior.</param>
        /// <param name="simulation">The simulation for which a behavior is created.</param>
        /// <param name="behaviors">The created behaviors.</param>
        public BehavioralBindingContext(IComponent component, ISimulation simulation, IBehaviorContainer behaviors) 
            : base(component, simulation, behaviors)
        {
        }

        /// <summary>
        /// Creates the derivatives for the specified function.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns>The derivatives with respect to all variables.</returns>
        public Dictionary<VariableNode, Node> CreateDerivatives(Node function)
        {
            var state = GetState<IBiasingSimulationState>();
            var bp = GetParameterSet<Parameters>();
            var comparer = new VariableNodeComparer(state.Comparer, Simulation.EntityBehaviors.Comparer, bp.VariableComparer);
            
            // Derive the function
            var derivatives = new Derivatives()
            {
                Variables = new HashSet<VariableNode>(comparer)
            };
            var nf = new NodeFinder();
            foreach (var variable in nf.Build(function).Where(v => v.NodeType == NodeTypes.Voltage || v.NodeType == NodeTypes.Current))
            {
                if (derivatives.Variables.Contains(variable))
                    continue;
                derivatives.Variables.Add(variable);
            }
            return derivatives.Derive(function) ?? new Dictionary<VariableNode, Node>(comparer);
        }

        /// <summary>
        /// Maps all the nodes that are referenced in the function.
        /// </summary>
        /// <typeparam name="T">The variable value type.</typeparam>
        /// <param name="factory">The factory for variables.</param>
        /// <param name="function">The function containing the variables.</param>
        /// <param name="ownBranch">Optionally a branch for the current behavior branch current.</param>
        /// <returns>The variables by their nodes.</returns>
        public Dictionary<VariableNode, IVariable<T>> GetVariableNodes<T>(IVariableFactory<IVariable<T>> factory, Node function, IVariable<T> ownBranch = null)
        {
            var state = GetState<IBiasingSimulationState>();
            var bp = GetParameterSet<Parameters>();
            var comparer = new VariableNodeComparer(state.Comparer, Simulation.EntityBehaviors.Comparer, bp.VariableComparer);
            var variables = new Dictionary<VariableNode, IVariable<T>>(comparer);

            var nf = new NodeFinder();
            foreach (var variable in nf.Build(function).Where(v => v.NodeType == NodeTypes.Voltage || v.NodeType == NodeTypes.Current))
            {
                if (!variables.ContainsKey(variable))
                    variables.Add(variable, GetVariableNode(factory, variable, ownBranch));
            }
            return variables;
        }

        /// <summary>
        /// Maps all the nodes that are referenced in the function and makes them discoverable by the function builder.
        /// </summary>
        /// <typeparam name="T">The variable value type.</typeparam>
        /// <param name="factory">The factory for variables.</param>
        /// <param name="function">The function containing the variables.</param>
        /// <param name="builder">The function builder.</param>
        /// <param name="ownBranch">Optionally, a branch for the current behavior branch current.</param>
        /// <returns>The variables by their nodes.</returns>
        public Dictionary<VariableNode, IVariable<T>> MapVariableNodes<T>(IVariableFactory<IVariable<T>> factory, Node function, IFunctionBuilder<T> builder, IVariable<T> ownBranch = null)
        {
            var variables = GetVariableNodes(factory, function, ownBranch);
            MapVariableNodes(variables, builder);
            return variables;
        }

        /// <summary>
        /// Maps the nodes in the dictionary such that they are discoverable by the function builder.
        /// </summary>
        /// <typeparam name="T">The variable value type.</typeparam>
        /// <param name="variables">The dictionary of variables.</param>
        /// <param name="builder">The function builder.</param>
        public void MapVariableNodes<T>(Dictionary<VariableNode, IVariable<T>> variables, IFunctionBuilder<T> builder)
        {
            builder.VariableFound += (sender, args) =>
            {
                if (args.Variable != null)
                    return; // Already found
                if (variables.TryGetValue(args.Node, out var value))
                    args.Variable = value;
            };
        }

        /// <summary>
        /// Remap a variable node to an <see cref="IVariable{T}"/>.
        /// </summary>
        /// <typeparam name="T">the variable type.</typeparam>
        /// <param name="factory">The variable factory.</param>
        /// <param name="node">The node.</param>
        /// <param name="ownBranch">The branch.</param>
        /// <returns>The variable.</returns>
        public IVariable<T> GetVariableNode<T>(IVariableFactory<IVariable<T>> factory, VariableNode node, IVariable<T> ownBranch = null)
        {
            switch (node.NodeType)
            {
                case NodeTypes.Voltage:
                    return factory.GetSharedVariable(node.Name);

                case NodeTypes.Current:
                    IBehaviorContainer container;
                    IBiasingBehavior tmpb;
                    IFrequencyBehavior tmpf;
                    
                    // Get the relevant behaviors
                    if (Simulation.EntityBehaviors.Comparer.Equals(node.Name, Behaviors.Name))
                        container = Behaviors;
                    else
                        container = Simulation.EntityBehaviors[node.Name];

                    if (container == Behaviors)
                    {
                        if (ownBranch == null)
                            throw new SpiceSharpException($"The behavior for {Entity.Name} does not define a branch current.");
                        return ownBranch;
                    }
                    else if (container.TryGetValue<IBranchedBehavior<T>>(out var branched))
                    {
                        // Best-case scenario! Our behaviors define a branched behavior!
                        return branched.Branch;
                    }
                    else if (typeof(T) == typeof(double) && container.TryGetValue(out tmpb) && tmpb is CurrentSources.Biasing biasing)
                    {
                        // If whatever is being is asked is the current from a current source, then we also don't have a problem
                        var result = new FuncVariable<double>($"I({biasing.Name})", () => biasing.Current, Units.Ampere);
                        return result as IVariable<T>;
                    }
                    else if (typeof(T) == typeof(Complex) && container.TryGetValue(out tmpf) && tmpf is CurrentSources.Frequency frequency)
                    {
                        // Current source = no problem
                        var result = new FuncVariable<Complex>($"I({frequency.Name})", () => frequency.ComplexCurrent, Units.Ampere);
                        return result as IVariable<T>;
                    }
                    else
                    {
                        var result = container.CreatePropertyGetter<T>("i");
                        if (result == null)
                            goto default;
                        SpiceSharpWarning.Warning(this, SpiceSharpBehavioral.Properties.Resources.LooseLinkCurrent.FormatString(container.Name));
                        return new FuncVariable<T>($"@{container.Name}[i]", result, Units.Ampere);
                    }

                default:
                    throw new SpiceSharpException($"Could not determine the variable {node.Name}");
            }
        }

        /// <summary>
        /// Creates the small-signal current of a component using the derivatives of its function. The current of a
        /// component without a branch current isn't a variable of the solver, so it is replaced by the variables that
        /// it depends on. There are no iterations in small-signal analysis that could take care of it.
        /// </summary>
        /// <param name="state">The complex simulation state.</param>
        /// <param name="derivatives">The nodes and their derivatives.</param>
        /// <param name="ownBranch">Optionally, a branch for the current behavior branch current.</param>
        /// <returns>The small-signal current.</returns>
        public LinearCurrent CreateLinearCurrent(IComplexSimulationState state, IEnumerable<(VariableNode Node, Func<Complex> Derivative)> derivatives, IVariable<Complex> ownBranch = null)
        {
            var result = new List<(IVariable<Complex>, Func<Complex>)>();
            var constants = new List<Func<Complex>>();
            foreach (var (node, derivative) in derivatives)
            {
                if (TryGetLinearCurrent(node, out var current))
                {
                    // Apply the chain rule
                    foreach (var (variable, inner) in current.Derivatives)
                        result.Add((variable, () => derivative() * inner()));
                    if (current.Constant != null)
                        constants.Add(() => derivative() * current.Constant());
                }
                else
                {
                    var variable = GetVariableNode(state, node, ownBranch);
                    if (state.Map.Contains(variable))
                        result.Add((variable, derivative));
                    else
                        SpiceSharpWarning.Warning(this, SpiceSharpBehavioral.Properties.Resources.UnlinkedSmallSignalCurrent.FormatString(node.Name, Entity.Name));
                }
            }

            Func<Complex> constant = null;
            if (constants.Count > 0)
            {
                constant = () =>
                {
                    Complex total = default;
                    foreach (var c in constants)
                        total += c();
                    return total;
                };
            }
            return new LinearCurrent(constant, result.ToArray());
        }

        /// <summary>
        /// Tries to describe the small-signal current of another component using the variables of the solver.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="current">The current.</param>
        /// <returns>
        /// <c>true</c> if the current could be described; otherwise, <c>false</c>. This is also the case if the
        /// component has a branch current, because that is already a variable of the solver.
        /// </returns>
        private bool TryGetLinearCurrent(VariableNode node, out LinearCurrent current)
        {
            current = null;
            if (node.NodeType != NodeTypes.Current || Simulation.EntityBehaviors.Comparer.Equals(node.Name, Behaviors.Name))
                return false;
            var container = Simulation.EntityBehaviors[node.Name];
            if (container.ContainsType<IBranchedBehavior<Complex>>() || !container.TryGetValue(out IFrequencyBehavior behavior))
                return false;

            switch (behavior)
            {
                case ILinearCurrentBehavior linear:
                    current = linear.LinearCurrent;
                    break;

                case CurrentSources.Frequency source:
                    current = new LinearCurrent(() => source.ComplexCurrent);
                    break;

                case Resistors.Frequency resistor when TryGetField(resistor, out OnePort<Complex> nodes):
                    current = new LinearCurrent(null,
                        (nodes.Positive, () => resistor.Conductance),
                        (nodes.Negative, () => -resistor.Conductance));
                    break;

                case VoltageControlledCurrentSources.FrequencyBehavior vccs when TryGetField(vccs, out TwoPort<Complex> nodes):
                    current = new LinearCurrent(null,
                        (nodes.Left.Positive, () => vccs.Parameters.Transconductance),
                        (nodes.Left.Negative, () => -vccs.Parameters.Transconductance));
                    break;

                case CurrentControlledCurrentSources.Frequency cccs when TryGetField(cccs, out IVariable<Complex> control):
                    current = new LinearCurrent(null,
                        (control, () => cccs.Parameters.Coefficient));
                    break;
            }
            return current != null;
        }

        /// <summary>
        /// Gets the variables of a behavior. SpiceSharp doesn't expose the variables that a behavior is connected to,
        /// so look for the private field that contains them.
        /// </summary>
        /// <typeparam name="T">The type of the field.</typeparam>
        /// <param name="behavior">The behavior.</param>
        /// <param name="value">The value of the field.</param>
        /// <returns>
        /// <c>true</c> if the field was found; otherwise, <c>false</c>.
        /// </returns>
        private static bool TryGetField<T>(IBehavior behavior, out T value)
        {
            for (var type = behavior.GetType(); type != null; type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType == typeof(T))
                    {
                        value = (T)field.GetValue(behavior);
                        return true;
                    }
                }
            }
            value = default;
            return false;
        }

        /// <summary>
        /// Converts any variables in a dictionary for a complex behavior that wishes to reuse it.
        /// </summary>
        /// <param name="variables">The variables.</param>
        /// <param name="builder">The complex function builder.</param>
        public void ConvertVariables(IReadOnlyDictionary<VariableNode, IVariable<double>> variables, IFunctionBuilder<Complex> builder)
        {
            builder.VariableFound += (sender, args) =>
            {
                if (args.Variable != null)
                    return; // Already found
                if (variables.TryGetValue(args.Node, out var value))
                    args.Variable = new FuncVariable<Complex>(value.Name, () => value.Value, value.Unit);
            };
        }
    }
}
