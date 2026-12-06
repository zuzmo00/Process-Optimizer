using System.Numerics;
using ProjectOptimizerAPI.Lib.Analysis.Model;
using ProjectOptimizerAPI.Lib.Interface;
using static ProjectOptimizerAPI.Lib.Analysis.FragmentChoices;

namespace ProjectOptimizerAPI.Lib.Analysis
{
	public sealed class ScenarioIndexer : IScenarioIndexer
	{
		private const string MissingChoiceMessage = "The choices do not select a branch at every reached gateway.";

		public ScenarioSelection Unrank(StructureFragment root, long index)
		{
			var choices = new List<ScenarioChoice>();
			Decode(root, index, choices);
			return new ScenarioSelection(index, ScenarioKeyFormatter.Format(choices), choices);
		}

		public long Rank(StructureFragment root, IReadOnlyList<ScenarioChoice> choices)
		{
			var chosenTargets = choices.ToDictionary(
				choice => choice.GatewayId,
				choice => choice.ChosenTargetIds.ToHashSet(StringComparer.Ordinal),
				StringComparer.Ordinal);
			return (long)Encode(root, chosenTargets);
		}

		private static BigInteger Encode(StructureFragment fragment, IReadOnlyDictionary<string, HashSet<string>> chosenTargets)
		{
			if (!IsChoice(fragment))
			{
				return EncodeMixedRadix(fragment.Children, chosenTargets);
			}

			var positions = SelectedPositions(fragment, chosenTargets);
			return OffsetOf(fragment, positions) + EncodeMixedRadix(SelectBranches(fragment, positions), chosenTargets);
		}

		private static BigInteger EncodeMixedRadix(IReadOnlyList<StructureFragment> parts, IReadOnlyDictionary<string, HashSet<string>> chosenTargets) =>
			parts.Aggregate(BigInteger.Zero, (index, part) => index * part.Count + Encode(part, chosenTargets));

		private static List<int> SelectedPositions(StructureFragment fragment, IReadOnlyDictionary<string, HashSet<string>> chosenTargets)
		{
			var targets = chosenTargets.GetValueOrDefault(GatewayIdOf(fragment)) ?? [];
			var positions = Enumerable.Range(0, fragment.Children.Count)
				.Where(position => targets.Contains(fragment.Children[position].EntryNodeId))
				.ToList();
			return positions.Count == 0 ? throw new InvalidOperationException(MissingChoiceMessage) : positions;
		}

		private static void Decode(StructureFragment fragment, BigInteger index, List<ScenarioChoice> choices)
		{
			if (IsChoice(fragment))
			{
				DecodeChoice(fragment, index, choices);
				return;
			}

			DecodeMixedRadix(fragment.Children, index, choices);
		}

		private static void DecodeChoice(StructureFragment fragment, BigInteger index, List<ScenarioChoice> choices)
		{
			var offset = index;
			foreach (var alternative in EnumerateAlternatives(fragment))
			{
				var branches = SelectBranches(fragment, alternative);
				var size = Product(branches);
				if (offset < size)
				{
					choices.Add(CreateChoice(fragment, branches));
					DecodeMixedRadix(branches, offset, choices);
					return;
				}

				offset -= size;
			}
		}

		private static void DecodeMixedRadix(IReadOnlyList<StructureFragment> parts, BigInteger index, List<ScenarioChoice> choices)
		{
			var digits = new BigInteger[parts.Count];
			var remaining = index;
			for (var position = parts.Count - 1; position >= 0; position--)
			{
				digits[position] = remaining % parts[position].Count;
				remaining /= parts[position].Count;
			}

			for (var position = 0; position < parts.Count; position++)
			{
				Decode(parts[position], digits[position], choices);
			}
		}
	}
}
