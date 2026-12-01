using System.Collections.Generic;
namespace Paperbunkr.App.Scraper.Import;

public abstract record LopRuleNode;

public sealed record LopRule(string Field, string Operator, string Value) : LopRuleNode;

public sealed record LopRuleGroup(string Operator, IReadOnlyList<LopRuleNode> Children) : LopRuleNode;

public sealed record LopExcludeRules(string Operator, string ExcludeMode, IReadOnlyList<LopRuleNode> Rules);
