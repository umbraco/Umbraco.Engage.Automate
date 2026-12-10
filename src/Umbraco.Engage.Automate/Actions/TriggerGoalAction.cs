using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Runs;
using Umbraco.Engage.Infrastructure.Analytics.Goals;

namespace Umbraco.Engage.Automate.Actions;

/// <summary>
/// Triggers an Engage goal by its key.
/// </summary>
/// <remarks>
/// Engage records a goal against the current visitor's pageview, which it only has while it handles
/// a visitor's page request (<see cref="IGoalService.TriggerGoalAsync(Guid, int)"/>). Automate runs
/// flows in the background, outside any request, so from a flow this action fails.
/// </remarks>
[Action("umbracoEngage.triggerGoal", "Trigger Goal",
    Description = "Triggers an Engage goal by its key. Engage only triggers goals while it handles a visitor's page request, and Automate runs flows in the background, so this action fails when run from a flow.",
    Group = "Engage",
    Icon = "icon-trophy",
    RequiredSections = [Constants.Sections.Engage])]
public sealed class TriggerGoalAction : ActionBase<TriggerGoalSettings, TriggerGoalOutput>
{
    private readonly IGoalService _goalService;

    public TriggerGoalAction(ActionInfrastructure infrastructure, IGoalService goalService)
        : base(infrastructure) => _goalService = goalService;

    public override async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var settings = context.GetSettings<TriggerGoalSettings>();

        if (!Guid.TryParse(settings.GoalKey, out var goalKey))
        {
            return ActionResult.Failed(
                new ArgumentException("A valid Goal Key (GUID) is required."),
                StepRunErrorCategory.Validation);
        }

        var triggered = await _goalService.TriggerGoalAsync(goalKey, settings.Value);

        if (!triggered)
        {
            return ActionResult.Failed(
                new InvalidOperationException(
                    $"Goal '{goalKey}' could not be triggered. Engage only triggers goals while it handles a visitor's page request, "
                    + "and Automate runs this flow in the background, outside any request. The goal may also not exist or be inactive."),
                StepRunErrorCategory.Validation);
        }

        return Success(new TriggerGoalOutput
        {
            GoalKey = goalKey,
            Value = settings.Value,
        });
    }
}
