using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DrawPre;

public sealed record KdyReferenceEvidence(uint ActionId, string File, string Method, int Line, uint[] Territories,
    bool CanApply, string Reason, DraftSkillRule? Geometry, double? DelayMs, double? LifetimeMs);
public sealed record KdyReferenceIndex(int Files, KdyReferenceEvidence[] Entries, string[] Notes)
{
    public static readonly KdyReferenceIndex Empty = new(0, [], []);
}

// Parses syntax and a restricted set of constants. Referenced scripts are never compiled or executed.
public static class KdyReferences
{
    private sealed record Cached(long Ticks, long Length, SyntaxTree Tree);
    private sealed record Bound(ExpressionSyntax Expression, Dictionary<string, double> Numbers, Dictionary<string, string> Bindings);
    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object CacheGate = new();
    private static readonly HashSet<string> BasicShapes = ["Circle", "Rect", "Fan", "Donut"];
    private static readonly HashSet<string> DrawProperties = ["Name", "Color", "Scale", "InnerScale", "Radian", "Owner", "Position", "Offset",
        "TargetObject", "TargetPosition", "Rotation", "FixRotation", "Delay", "DestoryAt", "ScaleMode"];

    public static KdyReferenceIndex Read(DraftSession session, DraftSkill[] selected, DraftOptions options)
    {
        if (!options.UseScriptReferences || selected.Length == 0) return KdyReferenceIndex.Empty;
        var root = string.IsNullOrWhiteSpace(options.ScriptReferenceDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncherCN", "pluginConfigs", "KodakkuAssist", "ScriptCache")
            : Path.GetFullPath(options.ScriptReferenceDirectory.Trim().Trim('"'));
        if (!Directory.Exists(root)) return new(0, [], ["未找到本机ScriptCache，使用记录候选及范围修订生成。"]);
        var results = new List<KdyReferenceEvidence>();
        var notes = new List<string>();
        var files = 0;
        long total = 0;
        var enumeration = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", enumeration).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (files >= 1024 || total > 32 * 1024 * 1024) { notes.Add("脚本参考扫描达到数量/大小上限，索引为部分结果。"); break; }
            try
            {
                var info = new FileInfo(path);
                if (info.Length > 2 * 1024 * 1024) { notes.Add("跳过过大的参考脚本：" + Path.GetFileName(path)); continue; }
                total += info.Length;
                SyntaxTree tree;
                lock (CacheGate)
                {
                    if (Cache.Count > 1024) Cache.Clear();
                    if (!Cache.TryGetValue(path, out var old) || old.Ticks != info.LastWriteTimeUtc.Ticks || old.Length != info.Length)
                    {
                        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                        tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path), new CSharpParseOptions(LanguageVersion.Preview), cancellationToken: timeout.Token);
                        Cache[path] = new(info.LastWriteTimeUtc.Ticks, info.Length, tree);
                    }
                    else tree = old.Tree;
                }
                files++;
                var syntax = tree.GetRoot();
                if (tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)) continue;
                foreach (var method in syntax.DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    var owner = method.Ancestors().OfType<ClassDeclarationSyntax>().FirstOrDefault();
                    var script = owner?.AttributeLists.SelectMany(a => a.Attributes).FirstOrDefault(a => AttributeName(a) == "ScriptType");
                    if (script == null || method.Body == null) continue;
                    var territories = Argument(script, "territorys")?.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>()
                        .Select(n => Number(n, [], [])).Where(n => n is > 0 and <= uint.MaxValue).Select(n => (uint)n!.Value).Distinct().ToArray() ?? [];
                    if (territories.Length == 0) continue;
                    foreach (var attribute in method.AttributeLists.SelectMany(a => a.Attributes).Where(a => AttributeName(a) == "ScriptMethod"))
                    {
                        if (Argument(attribute, "eventType")?.ToString().EndsWith(".StartCasting", StringComparison.Ordinal) != true) continue;
                        var conditions = Argument(attribute, "eventCondition")?.DescendantNodesAndSelf().OfType<LiteralExpressionSyntax>()
                            .Where(n => n.IsKind(SyntaxKind.StringLiteralExpression)).Select(n => n.Token.ValueText).ToArray() ?? [];
                        var actions = conditions.Where(c => c.StartsWith("ActionId:", StringComparison.Ordinal)).ToArray();
                        if (actions.Length != 1) continue;
                        foreach (var skill in selected)
                        {
                            var duty = options.TerritoryOverride > 0 ? [options.TerritoryOverride] :
                                (skill.Territories.Length > 0 ? skill.Territories : session.Territories).Where(t => t > 0).Distinct().ToArray();
                            if (duty.Length != 1 || !territories.Contains(duty[0]) || !Matches(actions[0][9..], skill.Action.Id)) continue;
                            var extra = conditions.Where(c => !c.StartsWith("ActionId:", StringComparison.Ordinal)).ToArray();
                            var scopeKnown = extra.All(c => c.StartsWith("SourceDataId:", StringComparison.Ordinal) && skill.SourceDataIds.Length > 0 &&
                                skill.SourceDataIds.All(id => Matches(c[13..], id)));
                            var evidence = ReadMethod(method, owner!, skill.Action.Id, Path.GetRelativePath(root, path), territories);
                            if (!scopeKnown) evidence = evidence with { CanApply = false, Reason = "包含未能覆盖当前来源的附加事件条件；仅作参考。" };
                            else if (extra.Length > 0 && evidence.Geometry != null)
                                evidence = evidence with { Geometry = evidence.Geometry with { SourceDataIds = skill.SourceDataIds.Order().Distinct().ToArray() } };
                            results.Add(evidence);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
            { notes.Add("参考脚本读取未完成：" + Path.GetFileName(path)); }
        }
        return new(files, results.ToArray(), notes.Distinct().ToArray());
    }

    public static DraftOptions Apply(KdyReferenceIndex index, DraftOptions options, List<string> notes)
    {
        var rules = options.SkillRules.ToList();
        foreach (var group in index.Entries.Where(e => e.CanApply && e.Geometry != null).GroupBy(e => e.ActionId))
        {
            if (rules.Any(r => r.ActionId == group.Key)) continue; // Explicit author corrections take precedence.
            var variants = group.GroupBy(e => JsonSerializer.Serialize(e.Geometry! with { Evidence = "", NameZh = "" }, JsonFormat.Compact)).ToArray();
            if (variants.Length != 1) { notes.Add($"技能{group.Key}存在相互冲突的本地脚本绘制参数，未自动采纳，见.references.json。"); continue; }
            var first = group.First();
            var evidence = string.Join("；", group.Select(e => $"{e.File}:{e.Line} {e.Method}").Distinct());
            rules.Add(first.Geometry! with { Evidence = evidence, Origin = "ScriptCache" });
        }
        notes.AddRange(index.Notes);
        notes.Add($"本地脚本参考：扫描{index.Files}份，匹配{index.Entries.Length}处；按同区域、同数字技能ID、StartCasting匹配，自动采纳{rules.Count - options.SkillRules.Length}项。");
        return options with { SkillRules = rules.ToArray() };
    }

    private static KdyReferenceEvidence ReadMethod(MethodDeclarationSyntax method, ClassDeclarationSyntax owner, uint action, string file, uint[] territories)
    {
        var line = method.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        KdyReferenceEvidence Reject(string reason) => new(action, file, method.Identifier.ValueText, line, territories, false, reason, null, null, null);
        var sends = method.Body!.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(i =>
            i.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SendDraw" } && i.ArgumentList.Arguments.Count == 3).ToArray();
        var basic = sends.Where(i => BasicShapes.Contains(MemberName(i.ArgumentList.Arguments[1].Expression))).ToArray();
        if (basic.Length != 1) return Reject(basic.Length == 0 ? "没有可静态提取的单个基础图形。" : "存在多个基础绘图调用，可能是组合范围，保留待确认。");
        var send = basic[0];
        if (send.ArgumentList.Arguments[0].Expression.ToString() != "DrawModeEnum.Default") return Reject("非默认危险范围绘图模式。");
        if (send.ArgumentList.Arguments[2].Expression is not IdentifierNameSyntax draw) return Reject("绘图参数不是可追踪的局部变量。");
        var variable = draw.Identifier.ValueText;
        var scoped = method.Body.DescendantNodes().Where(n => n.SpanStart < send.Span.End).ToArray();
        if (send.Ancestors().TakeWhile(n => n != method.Body).Any(ConditionalScope) || scoped.OfType<AwaitExpressionSyntax>().Any()) return Reject("绘图位于条件/循环/异步路径，仅作参考。");
        if (scoped.OfType<AssignmentExpressionSyntax>().Any(a => a.Left is MemberAccessExpressionSyntax m && m.Expression.ToString() == variable &&
            a.Ancestors().TakeWhile(n => n != method.Body).Any(ConditionalScope))) return Reject("绘图属性随分支改变，仅作参考。");
        if (scoped.OfType<AssignmentExpressionSyntax>().Any(a => a.Ancestors().TakeWhile(n => n != method.Body).Any(ConditionalScope)) ||
            scoped.Any(n => n is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax)) return Reject("局部数据随分支/循环改变，仅作参考。");
        if (scoped.OfType<AssignmentExpressionSyntax>().Any(a => !a.IsKind(SyntaxKind.SimpleAssignmentExpression) &&
            a.Left is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ScaleMode" }) ||
            scoped.Any(n => n.IsKind(SyntaxKind.PreIncrementExpression) || n.IsKind(SyntaxKind.PreDecrementExpression) ||
                n.IsKind(SyntaxKind.PostIncrementExpression) || n.IsKind(SyntaxKind.PostDecrementExpression))) return Reject("包含复合赋值或自增状态，保留人工确认。");

        var numbers = new Dictionary<string, double>();
        var bindings = method.ParameterList.Parameters.Where(p => p.Type?.ToString() == "Event").ToDictionary(p => p.Identifier.ValueText, _ => "Event");
        foreach (var constant in owner.Members.OfType<FieldDeclarationSyntax>().Where(f => f.Modifiers.Any(SyntaxKind.ConstKeyword)))
            foreach (var v in constant.Declaration.Variables)
                if (v.Initializer != null && Number(v.Initializer.Value, numbers, bindings) is {} n) numbers[v.Identifier.ValueText] = n;
        var props = new Dictionary<string, Bound>();
        var initialized = false;
        var accessories = method.ParameterList.Parameters.Where(p => p.Type?.ToString() == "ScriptAccessory").Select(p => p.Identifier.ValueText).ToHashSet();
        bool DefaultProperties(ExpressionSyntax expression) => expression is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetDefaultDrawProperties", Expression: MemberAccessExpressionSyntax
                { Name.Identifier.ValueText: "Data", Expression: IdentifierNameSyntax receiver } },
        } invocation && invocation.ArgumentList.Arguments.Count == 0 && accessories.Contains(receiver.Identifier.ValueText);
        foreach (var statement in method.Body.Statements.Where(s => s.SpanStart < send.SpanStart))
        {
            if (statement is LocalDeclarationStatementSyntax local)
                foreach (var v in local.Declaration.Variables)
                {
                    if (v.Initializer == null) continue;
                    if (v.Identifier.ValueText == variable)
                    {
                        initialized = DefaultProperties(v.Initializer.Value);
                        props.Clear();
                    }
                    else
                    {
                        if (Number(v.Initializer.Value, numbers, bindings) is {} number) numbers[v.Identifier.ValueText] = number;
                        if (Binding(v.Initializer.Value, bindings) is {} binding) bindings[v.Identifier.ValueText] = binding;
                    }
                }
            if (statement is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assign }) continue;
            if (assign.Left is IdentifierNameSyntax reset && reset.Identifier.ValueText == variable)
            {
                initialized = DefaultProperties(assign.Right);
                props.Clear();
            }
            else if (assign.Left is MemberAccessExpressionSyntax access && access.Expression.ToString() == variable)
                props[access.Name.Identifier.ValueText] = new(assign.Right, new(numbers), new(bindings));
            else if (assign.Left is IdentifierNameSyntax changed)
            {
                numbers.Remove(changed.Identifier.ValueText); bindings.Remove(changed.Identifier.ValueText);
                if (Number(assign.Right, numbers, bindings) is {} number) numbers[changed.Identifier.ValueText] = number;
                if (Binding(assign.Right, bindings) is {} binding) bindings[changed.Identifier.ValueText] = binding;
            }
        }
        if (!initialized || props.Keys.Any(p => !DrawProperties.Contains(p))) return Reject("绘图属性来源或动态解析模式不明确。");
        if (!props.TryGetValue("Color", out var color) || !DangerColor(color.Expression)) return Reject("安全色/自定义颜色绘图仅作参考。");
        if (props.TryGetValue("ScaleMode", out var scaleMode) && scaleMode.Expression.ToString().Contains("Distance", StringComparison.Ordinal)) return Reject("尺寸依赖实时距离。");
        if (scoped.OfType<AssignmentExpressionSyntax>().Any(a => a.Left is MemberAccessExpressionSyntax m && m.Expression.ToString() == variable &&
            m.Name.Identifier.ValueText == "ScaleMode" && a.Right.ToString().Contains("Distance", StringComparison.Ordinal))) return Reject("尺寸依赖实时距离。");
        if (!props.TryGetValue("Scale", out var scale) || Vector(scale) is not {} size || size.Length is < 1 or > 2) return Reject("范围尺寸不是可解析常量Vector2。");
        var shape = MemberName(send.ArgumentList.Arguments[1].Expression);
        if (shape == "Rect" && size.Length != 2) return Reject("矩形缺少独立长宽。");
        if (shape != "Rect" && size.Length > 1 && Math.Abs(size[0] - size[1]) > .001) return Reject("非等轴范围，无法简化为单个半径。");
        var delay = Scalar(props, "Delay", 0);
        var lifetime = Scalar(props, "DestoryAt", null);
        var angle = Scalar(props, "Radian", null);
        double? inner = null;
        if (props.TryGetValue("InnerScale", out var innerExpr) && Vector(innerExpr) is {} innerVector)
        {
            if (innerVector.Length > 1 && Math.Abs(innerVector[0] - innerVector[1]) > .001) return Reject("月环内圈不是等轴范围。");
            inner = innerVector[0];
        }
        if (shape == "Fan" && angle is not (> 0 and <= 6.283286)) return Reject("扇形全角度不是合法常量。");
        if (shape == "Donut" && (inner is not >= 0 || inner >= size[0])) return Reject("月环内半径不完整或不合法。");
        if (size.Any(n => !double.IsFinite(n) || n <= 0 || n > 2000)) return Reject("范围尺寸超出可采纳范围。");
        if (shape == "Donut" && (!angle.HasValue || Math.Abs(angle.Value - Math.PI * 2) > .001)) return Reject("月环全角度未明确，不能按完整月环生成。");

        var anchor = props.TryGetValue("Owner", out var own) ? Binding(own.Expression, own.Bindings) : null;
        var snapshot = false;
        if (props.TryGetValue("Position", out var position))
        {
            // Mixing a live Owner and an explicit Position is left for author review.
            if (anchor != null) return Reject("同时设置Owner与Position，锚点语义需确认。");
            anchor = Binding(position.Expression, position.Bindings);
            snapshot = anchor is "SourcePosition" or "TargetPosition";
        }
        anchor = anchor switch { "SourceId" or "SourcePosition" => "Source", "TargetId" or "TargetPosition" => "Target", "EffectPosition" => "EffectPosition", _ => null };
        if (anchor == null) return Reject("锚点不是当前事件的来源、目标或落点。");
        var fix = props.TryGetValue("FixRotation", out var fixExpr) ? fixExpr.Expression.ToString() : "false";
        if (fix is not ("false" or "true")) return Reject("FixRotation不是常量。");
        var rotation = Scalar(props, "Rotation", 0);
        var facing = fix == "true" ? "World" : "Owner";
        if (props.TryGetValue("Rotation", out var rotationExpr) && rotation == null)
        {
            var offset = SourceRotationOffset(rotationExpr);
            if (offset == null || fix != "true") return Reject("朝向依赖未解析的动态表达式。");
            rotation = offset;
            facing = "Cast";
        }
        if (props.TryGetValue("TargetObject", out var target))
        {
            if (Binding(target.Expression, target.Bindings) != "TargetId" || fix == "true") return Reject("定向目标或FixRotation组合需确认。");
            facing = "Target";
        }
        if (props.TryGetValue("TargetPosition", out var targetPos))
        {
            if (Binding(targetPos.Expression, targetPos.Bindings) != "TargetPosition" || fix == "true") return Reject("固定/动态目标坐标需人工确认。");
            facing = "TargetSnapshot";
        }
        if ((snapshot || anchor == "EffectPosition") && facing == "Owner")
        {
            if (shape is "Circle" or "Donut" && !props.ContainsKey("Offset")) { facing = "World"; rotation = 0; }
            else return Reject("固定位置范围没有可明确跟随的Owner。");
        }
        if (anchor == "Target" && facing is "Target" or "TargetSnapshot") return Reject("锚点与方向目标相同。");
        Point? offsetPosition = null;
        if (props.TryGetValue("Offset", out var off))
        {
            var v = Vector(off);
            if (v is not { Length: 3 }) return Reject("Offset不是常量Vector3。");
            offsetPosition = Point.From(new((float)v[0], (float)v[1], (float)v[2]));
            if (offsetPosition == null) return Reject("Offset超出有效范围。");
        }
        if (rotation == null || !double.IsFinite(rotation.Value) || Math.Abs(rotation.Value) > Math.PI * 20) return Reject("旋转偏移超出有效范围。");
        var rule = new DraftSkillRule { ActionId = action, Enabled = true, Shape = shape, Anchor = anchor,
            Width = shape == "Rect" ? (float)size[0] : null, Length = shape == "Rect" ? (float)size[1] : null,
            Radius = shape != "Rect" ? (float)size[0] : null, InnerRadius = inner.HasValue ? (float)inner.Value : null,
            AngleDegrees = shape == "Fan" ? (float)Math.Min(360, angle!.Value * 180 / Math.PI) : null,
            SnapshotPosition = snapshot, FacingMode = facing, RotationOffsetDegrees = (float)(rotation!.Value * 180 / Math.PI), Offset = offsetPosition,
            Evidence = $"{file}:{line} {method.Identifier.ValueText}", Origin = "ScriptCache" };
        return new(action, file, method.Identifier.ValueText, line, territories, delay == 0,
            delay == 0 ? "同区域/同技能/读条事件的单一常量危险范围；时长仍使用当前读条。" : "含延迟或未知Delay，仅列参考，不自动套用预警时机。", rule, delay, lifetime);
    }

    private static bool ConditionalScope(SyntaxNode n) => n is IfStatementSyntax or ElseClauseSyntax or SwitchStatementSyntax or SwitchExpressionSyntax
        or ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax;
    private static bool DangerColor(ExpressionSyntax expression) => expression switch
    {
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DefaultDangerColor" } => true,
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax m } when m.Name.Identifier.ValueText is "WithW" or "WithAlpha" => DangerColor(m.Expression),
        _ => false,
    };
    private static string AttributeName(AttributeSyntax a) => a.Name.ToString().Split('.').Last().Replace("Attribute", "", StringComparison.Ordinal);
    private static ExpressionSyntax? Argument(AttributeSyntax a, string name) => a.ArgumentList?.Arguments.FirstOrDefault(p => p.NameColon?.Name.Identifier.ValueText == name)?.Expression;
    private static string MemberName(ExpressionSyntax e) => e is MemberAccessExpressionSyntax m ? m.Name.Identifier.ValueText : e.ToString();
    private static bool Matches(string condition, uint id)
    {
        if (uint.TryParse(condition, NumberStyles.None, CultureInfo.InvariantCulture, out var exact)) return id == exact;
        if (!condition.StartsWith("regex:", StringComparison.Ordinal) || condition.Length > 256) return false;
        var pattern = condition[6..];
        if (!pattern.StartsWith('^') || !pattern.EndsWith('$') || pattern[1..^1].Any(c => !char.IsAsciiDigit(c) && !"()[]-|".Contains(c))) return false;
        var combinations = 1;
        foreach (Match bracket in Regex.Matches(pattern, "\\[([^]]+)\\]", RegexOptions.CultureInvariant))
        {
            var choices = bracket.Groups[1].Value.Contains('-') ? 10 : bracket.Groups[1].Value.Distinct().Count();
            combinations *= Math.Max(1, choices);
            if (combinations > 256) return false;
        }
        try { return Regex.IsMatch(id.ToString(CultureInfo.InvariantCulture), "\\A(?:" + condition[6..] + ")\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(20)); }
        catch (Exception ex) when (ex is ArgumentException or RegexMatchTimeoutException or NotSupportedException) { return false; }
    }

    private static double? Scalar(Dictionary<string, Bound> props, string key, double? fallback) => props.TryGetValue(key, out var value)
        ? Number(value.Expression, value.Numbers, value.Bindings) : fallback;
    private static double[]? Vector(Bound value)
    {
        var args = value.Expression switch { ObjectCreationExpressionSyntax c => c.ArgumentList?.Arguments,
            ImplicitObjectCreationExpressionSyntax c => c.ArgumentList.Arguments, _ => null };
        if (args == null || args.Value.Count is < 1 or > 3) return null;
        var numbers = args.Value.Select(a => Number(a.Expression, value.Numbers, value.Bindings)).ToArray();
        return numbers.All(n => n.HasValue && double.IsFinite(n.Value)) ? numbers.Select(n => n!.Value).ToArray() : null;
    }
    private static string? Binding(ExpressionSyntax expression, Dictionary<string, string> bindings)
    {
        if (expression is ParenthesizedExpressionSyntax p) return Binding(p.Expression, bindings);
        if (expression is CastExpressionSyntax c) return Binding(c.Expression, bindings);
        if (expression is IdentifierNameSyntax id) return bindings.GetValueOrDefault(id.Identifier.ValueText);
        if (expression is MemberAccessExpressionSyntax m && Binding(m.Expression, bindings) == "Event") return m.Name.Identifier.ValueText;
        if (expression is ElementAccessExpressionSyntax e && Binding(e.Expression, bindings) == "Event" && e.ArgumentList.Arguments.Count == 1 && e.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax key)
            return key.Token.ValueText;
        if (expression is InvocationExpressionSyntax call)
        {
            if (call.ArgumentList.Arguments.Count == 0) return Binding(call.Expression, bindings);
            if (call.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "JsonConvert" }, Name: GenericNameSyntax { Identifier.ValueText: "DeserializeObject" } } && call.ArgumentList.Arguments.Count == 1)
                return Binding(call.ArgumentList.Arguments[0].Expression, bindings);
        }
        return null;
    }
    private static double? SourceRotationOffset(Bound value)
    {
        if (Binding(value.Expression, value.Bindings) == "SourceRotation") return 0;
        if (value.Expression is BinaryExpressionSyntax b && Binding(b.Left, value.Bindings) == "SourceRotation" && Number(b.Right, value.Numbers, value.Bindings) is {} right)
            return b.IsKind(SyntaxKind.AddExpression) ? right : b.IsKind(SyntaxKind.SubtractExpression) ? -right : null;
        return null;
    }
    private static double? Number(ExpressionSyntax expression, Dictionary<string, double> numbers, Dictionary<string, string> bindings, int depth = 0)
    {
        if (depth > 12) return null;
        double? N(ExpressionSyntax e) => Number(e, numbers, bindings, depth + 1);
        if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NumericLiteralExpression))
            return Convert.ToDouble(literal.Token.Value, CultureInfo.InvariantCulture);
        if (expression is IdentifierNameSyntax identifier) return numbers.TryGetValue(identifier.Identifier.ValueText, out var number) ? number : null;
        if (expression is ParenthesizedExpressionSyntax p) return N(p.Expression);
        if (expression is CastExpressionSyntax cast && N(cast.Expression) is {} castValue)
            return cast.Type.ToString() switch { "float" => float.IsFinite((float)castValue) ? (float)castValue : null,
                "double" or "decimal" => castValue, "int" when castValue is >= int.MinValue and <= int.MaxValue => Math.Truncate(castValue),
                "uint" when castValue is >= 0 and <= uint.MaxValue => Math.Truncate(castValue), _ => null };
        if (expression is PrefixUnaryExpressionSyntax u && N(u.Operand) is {} operand)
            return u.IsKind(SyntaxKind.UnaryMinusExpression) ? -operand : u.IsKind(SyntaxKind.UnaryPlusExpression) ? operand : null;
        if (expression is MemberAccessExpressionSyntax member && member.Name.Identifier.ValueText is "PI" or "Pi" && member.Expression.ToString() is "MathF" or "Math" or "float" or "double") return Math.PI;
        if (expression is BinaryExpressionSyntax binary && N(binary.Left) is {} left && N(binary.Right) is {} right)
        {
            var result = binary.Kind() switch { SyntaxKind.AddExpression => left + right, SyntaxKind.SubtractExpression => left - right,
                SyntaxKind.MultiplyExpression => left * right, SyntaxKind.DivideExpression when right != 0 => left / right, _ => double.NaN };
            return double.IsFinite(result) ? result : null;
        }
        if (expression is InvocationExpressionSyntax call && call.ArgumentList.Arguments.Count == 0 && call.Expression is MemberAccessExpressionSyntax degrees && degrees.Name.Identifier.ValueText == "DegToRad" && N(degrees.Expression) is {} angle)
            return angle * Math.PI / 180;
        return null;
    }
}
