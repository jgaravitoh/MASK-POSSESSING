using System;

public class DecisionNode : Node
{
    private Func<bool> condition;
    private Node trueNode;
    private Node falseNode;

    public DecisionNode(Func<bool> condition, Node trueNode, Node falseNode)
    {
        this.condition = condition;
        this.trueNode = trueNode;
        this.falseNode = falseNode;
    }

    public override void Execute()
    {
        if (condition())
            trueNode.Execute();
        else
            falseNode.Execute();
    }
}
