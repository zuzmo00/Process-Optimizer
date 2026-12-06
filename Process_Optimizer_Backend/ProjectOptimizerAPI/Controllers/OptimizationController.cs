using Microsoft.AspNetCore.Mvc;
using ProjectOptimizerAPI.Lib.Interface;
using ProjectOptimizerLib.DTO;

namespace ProjectOptimizerAPI.Controllers
{
	[Route("api/projects/{projectId:guid}")]
	public sealed class OptimizationController(IOptimizationService optimizationService) : ApiControllerBase
	{
		/// <summary>Returns the dependency matrix of the project's diagram: which node depends on which, with the duration and cost of every node.</summary>
		/// <param name="projectId">The identifier of the project.</param>
		/// <returns>The nodes in topological order, the 0/1 matrix and the duration, cost and parallelizable vectors.</returns>
		/// <response code="200">The dependency matrix.</response>
		/// <response code="401">No valid bearer token was sent.</response>
		/// <response code="404">You have no project with the given identifier.</response>
		/// <response code="409">The diagram has errors and cannot be converted to a matrix.</response>
		[HttpGet("matrix")]
		[ProducesResponseType(typeof(ApiResponse<DependencyMatrixDTO>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
		public async Task<IActionResult> GetMatrix(Guid projectId) =>
			Success(await optimizationService.GetMatrixAsync(projectId));

		/// <summary>Finds the scenario with the lowest total duration (Time) or total cost (Cost) with a MILP solver; ties are broken by the other value.</summary>
		/// <param name="projectId">The identifier of the project.</param>
		/// <param name="query">The objective to minimise: Time or Cost.</param>
		/// <returns>The minimal totals, the optimal scenario with its schedule, and the optimized process as frontend JSON and as BPMN XML.</returns>
		/// <response code="200">The optimal plan.</response>
		/// <response code="400">The objective is missing or invalid.</response>
		/// <response code="401">No valid bearer token was sent.</response>
		/// <response code="404">You have no project with the given identifier.</response>
		/// <response code="409">The diagram has errors, too many scenarios to index, or the solver found no optimal plan in time.</response>
		[HttpGet("optimization")]
		[ProducesResponseType(typeof(ApiResponse<OptimizationResultDTO>), StatusCodes.Status200OK)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status401Unauthorized)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
		[ProducesResponseType(typeof(ApiResponse), StatusCodes.Status409Conflict)]
		public async Task<IActionResult> Optimize(Guid projectId, [FromQuery] OptimizationQueryDTO query) =>
			Success(await optimizationService.OptimizeAsync(projectId, query));
	}
}
