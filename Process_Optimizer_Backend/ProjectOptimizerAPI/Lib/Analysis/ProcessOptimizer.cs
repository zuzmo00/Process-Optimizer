using Google.OrTools.LinearSolver;
using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerAPI.Lib.Exceptions;
using ProjectOptimizerAPI.Lib.Helper;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerAPI.Lib.Analysis
{
	public sealed class ProcessOptimizer : IProcessOptimizer
	{
		public const string SolverId = "SCIP";
		private const double RelativeTolerance = 1e-6;
		private const double ChosenThreshold = 0.5;
		private const string SolverUnavailableMessage = "The SCIP solver is not available.";

		public string SolverName => SolverId;

		public IReadOnlyList<ScenarioChoice> Optimize(DependencyMatrix matrix, EOptimizationObjective objective)
		{
			using var solver = Solver.CreateSolver(SolverId) ?? throw new InvalidOperationException(SolverUnavailableMessage);
			solver.SetTimeLimit(AnalysisLimits.OptimizationTimeLimitSeconds * 1000L);
			var model = new MilpModel(solver, matrix);
			var (primary, secondary) = objective == EOptimizationObjective.Time ? (model.Duration, model.Cost) : (model.Cost, model.Duration);
			var best = Minimize(solver, primary);
			solver.Add(primary <= best + RelativeTolerance * Math.Max(1d, Math.Abs(best)));
			Minimize(solver, secondary);
			return model.ReadChoices();
		}

		private static double Minimize(Solver solver, LinearExpr objective)
		{
			solver.Minimize(objective);
			if (solver.Solve() != Solver.ResultStatus.OPTIMAL)
			{
				throw new ConflictException(ErrorMessages.OptimizationNotSolved);
			}

			return solver.Objective().Value();
		}

		private static bool IsChosen(Variable variable) => variable.SolutionValue() > ChosenThreshold;

		private sealed class MilpModel
		{
			private readonly DependencyMatrix _matrix;
			private readonly Variable[] _runs;
			private readonly Dictionary<(int Source, int Target), Variable> _flows = [];

			public MilpModel(Solver solver, DependencyMatrix matrix)
			{
				_matrix = matrix;
				var durations = matrix.Nodes.Select(node => (double)node.Duration).ToArray();
				var maxStarts = ComputeMaxStarts(durations);
				_runs = solver.MakeBoolVarArray(matrix.Size, "x");
				var starts = Enumerable.Range(0, matrix.Size).Select(node => solver.MakeNumVar(0, maxStarts[node], $"s_{node}")).ToArray();
				var makespan = solver.MakeNumVar(0, Enumerable.Range(0, matrix.Size).Select(node => maxStarts[node] + durations[node]).DefaultIfEmpty(0).Max(), "T");
				for (var source = 0; source < matrix.Size; source++)
				{
					foreach (var target in matrix.Successors(source))
					{
						_flows[(source, target)] = solver.MakeBoolVar($"y_{source}_{target}");
						solver.Add(starts[target] - starts[source] - durations[source] * _runs[source] >= 0);
					}

					if (matrix.Successors(source).Count == 0)
					{
						solver.Add(makespan - starts[source] - durations[source] * _runs[source] >= 0);
					}
				}

				for (var node = 0; node < matrix.Size; node++)
				{
					AddIncomingRule(solver, node);
					AddOutgoingRule(solver, node);
				}

				Duration = makespan;
				Cost = matrix.Nodes.Select((node, position) => (double)node.Cost * _runs[position]).ToArray().Sum();
			}

			public LinearExpr Duration { get; }

			public LinearExpr Cost { get; }

			public IReadOnlyList<ScenarioChoice> ReadChoices() =>
				Enumerable.Range(0, _matrix.Size)
					.Where(node => IsChoice(node) && IsChosen(_runs[node]))
					.Select(CreateChoice)
					.ToList();

			private double[] ComputeMaxStarts(double[] durations)
			{
				var maxStarts = new double[_matrix.Size];
				for (var node = 0; node < _matrix.Size; node++)
				{
					maxStarts[node] = _matrix.Predecessors(node).Select(source => maxStarts[source] + durations[source]).DefaultIfEmpty(0).Max();
				}

				return maxStarts;
			}

			private void AddIncomingRule(Solver solver, int node)
			{
				var incoming = _matrix.Predecessors(node).Select(source => _flows[(source, node)]).ToArray();
				if (incoming.Length == 0)
				{
					_runs[node].SetBounds(1, 1);
					return;
				}

				foreach (var flow in incoming)
				{
					solver.Add(_runs[node] - flow >= 0);
				}

				solver.Add(_runs[node] - incoming.Sum() <= 0);
			}

			private void AddOutgoingRule(Solver solver, int node)
			{
				var outgoing = Outgoing(node).ToArray();
				if (IsChoice(node))
				{
					var chosenCount = outgoing.Sum() - _runs[node];
					solver.Add(_matrix.Nodes[node].Kind == EFlowNodeKind.InclusiveGateway ? chosenCount >= 0 : chosenCount == 0);
				}

				foreach (var flow in outgoing)
				{
					solver.Add(IsChoice(node) ? _runs[node] - flow >= 0 : flow - _runs[node] == 0);
				}
			}

			private bool IsChoice(int node) =>
				_matrix.Nodes[node].Kind is EFlowNodeKind.ExclusiveGateway or EFlowNodeKind.EventBasedGateway or EFlowNodeKind.InclusiveGateway
				&& _matrix.Successors(node).Count >= AnalysisLimits.MinBranchingFlows;

			private IEnumerable<Variable> Outgoing(int node) => _matrix.Successors(node).Select(target => _flows[(node, target)]);

			private ScenarioChoice CreateChoice(int node)
			{
				var gateway = _matrix.Nodes[node];
				var chosenTargetIds = _matrix.Successors(node)
					.Where(target => IsChosen(_flows[(node, target)]))
					.Select(target => _matrix.Nodes[target].BpmnId)
					.Order(StringComparer.Ordinal)
					.ToList();
				return new ScenarioChoice(gateway.BpmnId, gateway.Kind, gateway.IsControllable, chosenTargetIds);
			}
		}
	}
}
