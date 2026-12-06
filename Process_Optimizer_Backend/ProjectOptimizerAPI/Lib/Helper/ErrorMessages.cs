namespace ProjectOptimizerAPI.Lib.Helper
{
	public static class ErrorMessages
	{
		public const string DiagramNotFound = "The project has no diagram.";
		public const string ScenarioNotFound = "The scenario does not exist for this diagram.";
		public const string DiagramHasErrors = "The diagram has errors and cannot be analysed.";
		public const string TooManyScenarios = "The diagram has too many scenarios to index.";
		public const string TooManyScenariosToList = "The diagram has more than 1000 scenarios; request them one by one.";
		public const string AuthenticationRequired = "Authentication is required.";
		public const string InvalidCredentials = "Invalid e-mail or password.";
		public const string EmailTaken = "An account with this e-mail address already exists.";
		public const string DisplayNameTooShort = "The display name must be 2 to 100 characters long.";
		public const string OptimizationNotSolved = "The optimizer could not find an optimal plan within the time limit.";
	}
}
