using ai.behaviours;
using Cultiway.Content.Interaction;
using Cultiway.Core.Coordination;

namespace Cultiway.Content.Behaviours.Masters;

/// <summary>师父的日常传授同样需要弟子同意并赴约。</summary>
public class BehTeachApprentice : BehaviourActionActor
{
    /// <inheritdoc />
    public override BehResult execute(Actor actor) =>
        Meetings.Start(CoordinatedActivityService.Main, actor, true) ? BehResult.Continue : BehResult.Stop;
}
