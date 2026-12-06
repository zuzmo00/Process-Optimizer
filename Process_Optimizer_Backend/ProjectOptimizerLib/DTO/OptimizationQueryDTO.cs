using System.ComponentModel.DataAnnotations;
using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerLib.DTO
{
	public sealed class OptimizationQueryDTO
	{
		/// <summary>The value to minimise: Time (total duration) or Cost (total cost). Ties are broken by the other value.</summary>
		[Required(ErrorMessage = "The objective is required.")]
		[EnumDataType(typeof(EOptimizationObjective), ErrorMessage = "The objective must be Time or Cost.")]
		public EOptimizationObjective? Objective { get; set; }
	}
}
