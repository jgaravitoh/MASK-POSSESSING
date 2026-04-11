using System;

public class ActionNode : Node
{
    private Action action;

    public ActionNode(Action action)
    {
        this.action = action;
    }

    public override void Execute()
    {
        action.Invoke();
    }
}
