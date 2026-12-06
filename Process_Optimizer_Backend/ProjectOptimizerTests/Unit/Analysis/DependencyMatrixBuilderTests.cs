using ProjectOptimizerAPI.Lib.Analysis;
using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerLib.Enum;
using ProjectOptimizerTests.Infrastructure;

namespace ProjectOptimizerTests.Unit.Analysis
{
	public sealed class DependencyMatrixBuilderTests
	{
		private static readonly ProjectContext Context = new(Guid.Parse("0f6a1d5e-2b7c-4e33-9a51-6c0d8e2f4b17"), ETimeUnit.Days, "EUR");

		private static readonly string[] WorkedExampleOrder = ["S", "A", "G1", "B", "C", "G2", "D", "G3", "E", "F", "G4", "End"];

		private static readonly int[][] WorkedExampleMatrix =
		[
			[1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
			[0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0],
			[0, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0],
			[0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0],
			[0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0],
			[0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0],
			[0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0],
			[0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0],
			[0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0],
			[0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0],
			[0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1],
			[0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1]
		];

		private readonly AnalysisTestComponents _components = AnalysisTestComponents.Create();
		private readonly DependencyMatrixBuilder _builder = new();

		[Fact]
		public void Build_WorkedExample_OrdersNodesTopologically()
		{
			var matrix = _builder.Build(_components.Parser.Parse(BpmnFixtures.WorkedExample));

			Assert.Equal(WorkedExampleOrder, matrix.Nodes.Select(node => node.BpmnId));
		}

		[Fact]
		public void Build_WorkedExample_MatchesTheSpecifiedFullMatrix()
		{
			var matrix = _builder.Build(_components.Parser.Parse(BpmnFixtures.WorkedExample));

			Assert.Equal(WorkedExampleMatrix.Length, matrix.Size);
			for (var row = 0; row < matrix.Size; row++)
			{
				Assert.Equal(WorkedExampleMatrix[row], matrix.Cells[row]);
			}
		}

		[Fact]
		public void Build_WorkedExample_ListsPredecessorsAndSuccessors()
		{
			var matrix = _builder.Build(_components.Parser.Parse(BpmnFixtures.WorkedExample));

			Assert.Equal(new[] { 3, 4 }, matrix.Successors(2));
			Assert.Equal(new[] { 3, 4 }, matrix.Predecessors(5));
			Assert.Empty(matrix.Predecessors(0));
			Assert.Empty(matrix.Successors(11));
		}

		[Fact]
		public void ToDto_WorkedExample_ReturnsVectorsAndNodes()
		{
			var matrix = _builder.Build(_components.Parser.Parse(BpmnFixtures.WorkedExample));

			var dto = _builder.ToDto(matrix, Context);

			Assert.Equal(Context.ProjectId, dto.ProjectId);
			Assert.Equal(ETimeUnit.Days, dto.TimeUnit);
			Assert.Equal("EUR", dto.Currency);
			Assert.Equal(DependencyMatrixBuilder.Convention, dto.Convention);
			Assert.Equal(new decimal[] { 0, 5, 0, 10, 8, 0, 4, 0, 2, 1, 0, 0 }, dto.Duration);
			Assert.Equal(new decimal[] { 0, 4000, 0, 8000, 6000, 0, 2000, 0, 3000, 5000, 0, 0 }, dto.Cost);
			Assert.Equal(WorkedExampleMatrix.Select((row, index) => row[index] == 1), dto.Parallelizable);
			Assert.Equal(WorkedExampleMatrix.Select(row => row.ToList()), dto.Matrix);
			var gateway = dto.Nodes[7];
			Assert.Equal(7, gateway.Index);
			Assert.Equal("G3", gateway.BpmnId);
			Assert.Equal(EFlowNodeKind.ExclusiveGateway, gateway.Kind);
			Assert.Equal(EGatewayDirection.Split, gateway.GatewayDirection);
		}

		[Theory]
		[InlineData(3)]
		[InlineData(11)]
		[InlineData(29)]
		public void Build_RandomDiagram_IsStrictlyUpperTriangularWithOneMarkPerFlow(int seed)
		{
			var graph = _components.Parser.Parse(RandomDiagramGenerator.Generate(seed));

			var matrix = _builder.Build(graph);

			var marks = 0;
			for (var row = 0; row < matrix.Size; row++)
			{
				for (var column = 0; column < row; column++)
				{
					Assert.Equal(0, matrix.Cells[row][column]);
				}

				marks += matrix.Successors(row).Count;
			}

			Assert.Equal(graph.Edges.Select(edge => (edge.SourceId, edge.TargetId)).Distinct().Count(), marks);
		}
	}
}
