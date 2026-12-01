var rule = PluginConditionGroup.And(
    new PluginCondition(SmartListField.Rating, SmartListOperator.GreaterThan, "0"),
    new PluginCondition(SmartListField.Checked, SmartListOperator.Is, "false"));

return Environment.Rules.Evaluate(rule).ToList();
