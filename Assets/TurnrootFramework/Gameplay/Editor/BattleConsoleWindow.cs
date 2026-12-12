using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Characters.Components;
using Turnroot.Characters.Stats;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.Combat;
using Turnroot.Gameplay.Combat.FundamentalComponents.Battles;
using Turnroot.Gameplay.Combat.FundamentalComponents.Battles.Environment;
using Turnroot.Gameplay.Combat.FundamentalComponents.Battles.NPCs;
using Turnroot.Gameplay.Maps;
using Turnroot.Gameplay.Objects;
using Turnroot.Skills;
using UnityEditor;
using UnityEngine;

namespace Turnroot.EditorTools
{
    public class BattleConsoleWindow : EditorWindow
    {
        private readonly List<ConsoleEntry> _entries = new();
        private readonly List<string> _history = new();
        private string _input = "b.context.units.allies";
        private Vector2 _scroll;
        private int _historyIndex = -1;
        private GUIStyle _inputStyle;
        private GUIStyle _commandStyle;
        private GUIStyle _outputStyle;
        private Font _monoFont;

        [MenuItem("Tools/Turnroot/Battle Console")]
        public static void ShowWindow()
        {
            var window = GetWindow<BattleConsoleWindow>("Battle Console");
            window.minSize = new Vector2(420f, 260f);
            window.Show();
        }

        private void OnGUI()
        {
            _monoFont ??= Font.CreateDynamicFontFromOSFont(
                new[] { "Consolas", "Cascadia Mono", "Courier New", "monospace" },
                12
            );
            _inputStyle ??= new GUIStyle(EditorStyles.textField) { font = _monoFont, fontSize = 13, richText = false };
            _commandStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                font = _monoFont,
                fontSize = 12,
                richText = false,
            };
            _outputStyle ??= new GUIStyle(EditorStyles.label)
            {
                font = _monoFont,
                richText = false,
                wordWrap = true,
                fontSize = 12,
            };

            var activeBattle = TryGetActiveBattle(out var battle);
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (activeBattle)
            {
                GUILayout.Label("ACTIVE", EditorStyles.miniLabel);
                GUILayout.Label(battle.MapGrid != null ? battle.MapGrid.MapName : battle.name, EditorStyles.toolbarButton);
            }
            else
            {
                GUILayout.Label("NO ACTIVE BATTLE", EditorStyles.miniLabel);
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Copy", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                GUIUtility.systemCopyBuffer = BuildTranscript();
            }
            if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                _entries.Clear();
            }
            if (GUILayout.Button("Help", EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                AddHelp();
            }
            EditorGUILayout.EndHorizontal();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            foreach (var entry in _entries)
            {
                var command = "> " + entry.Command;
                var commandHeight = _commandStyle.CalcHeight(new GUIContent(command), position.width);
                EditorGUILayout.SelectableLabel(command, _commandStyle, GUILayout.Height(Mathf.Max(commandHeight, 18f)));
                var height = _outputStyle.CalcHeight(
                    new GUIContent(entry.Output),
                    Mathf.Max(300f, position.width - 28f)
                );
                EditorGUILayout.SelectableLabel(entry.Output, _outputStyle, GUILayout.Height(Mathf.Max(height, 18f)));
                EditorGUILayout.Space(4f);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            GUI.SetNextControlName("BattleConsoleInput");
            _input = EditorGUILayout.TextField(_input, _inputStyle);
            if (GUILayout.Button("Run", GUILayout.Width(55f)))
            {
                RunInput();
            }
            EditorGUILayout.EndHorizontal();

            var e = Event.current;
            if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "BattleConsoleInput")
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    RunInput();
                    e.Use();
                }
                else if (e.keyCode == KeyCode.UpArrow && _history.Count > 0)
                {
                    _historyIndex = _historyIndex < 0
                        ? _history.Count - 1
                        : Mathf.Max(0, _historyIndex - 1);
                    _input = _history[_historyIndex];
                    e.Use();
                }
                else if (e.keyCode == KeyCode.DownArrow && _history.Count > 0)
                {
                    _historyIndex = Mathf.Min(_history.Count - 1, _historyIndex + 1);
                    _input = _historyIndex >= 0 ? _history[_historyIndex] : string.Empty;
                    e.Use();
                }
            }
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void RunInput()
        {
            var command = _input?.Trim();
            if (string.IsNullOrEmpty(command))
            {
                return;
            }
            _history.Remove(command);
            _history.Add(command);
            _historyIndex = -1;

            if (command.Equals("clear", StringComparison.OrdinalIgnoreCase))
            {
                _entries.Clear();
                _input = string.Empty;
                return;
            }
            if (command.Equals("help", StringComparison.OrdinalIgnoreCase))
            {
                AddHelp();
                _input = string.Empty;
                return;
            }
            if (!TryGetActiveBattle(out var battle))
            {
                _entries.Add(new ConsoleEntry(command, "No active battle."));
                _input = string.Empty;
                return;
            }
            try
            {
                var root = BuildBattleObject(battle);
                var result = Evaluate(command, root);
                _entries.Add(new ConsoleEntry(command, ConsoleValue.Format(result)));
            }
            catch (Exception ex)
            {
                _entries.Add(new ConsoleEntry(command, "Error: " + ex.Message));
            }
            _input = string.Empty;
            _scroll.y = float.MaxValue;
        }

        private string BuildTranscript()
        {
            var builder = new StringBuilder();
            foreach (var entry in _entries)
            {
                builder.Append("> ").Append(entry.Command).Append('\n');
                builder.Append(entry.Output).Append("\n\n");
            }
            return builder.ToString().TrimEnd();
        }

        private void AddHelp()
        {
            _entries.Add(new ConsoleEntry(
                "help",
                "Battle Console expressions\n" +
                "Examples:\n" +
                "  b.map.features\n" +
                "  b.map.weather.is_sunny\n" +
                "  b.map.features.doors.unlocked\n" +
                "  b.map.features.treasure\n" +
                "  b.map.occupied_spaces\n" +
                "  b.map.points.at(2, 3)\n" +
                "  b.context.conditions.met\n" +
                "  b.context.enemies.generic.byspecies(\"Isopod\")\n" +
                "  b.context.units.allies[\"Felicity\"].stats.strength.bonus\n" +
                "  b.context.units.allies[\"Felicity\"].skills.active\n" +
                "  b.context.units.allies.pluck(\"hp\")\n" +
                "  b.context.units.allies.sum(\"hp\")\n" +
                "  b.context.current_turn\n\n" +
                "Useful list methods:\n" +
                "  .count  .any  .empty  .names  .values  .first  .last\n" +
                "  .byname(\"...\")  .byid(\"...\")  .byclass(\"...\")  .byspecies(\"...\")\n" +
                "  .by_type(\"door\")  .at(row, col)  .where(\"field\", \"...\")\n" +
                "  .pluck(\"field\")  .sum(\"field\")  .min(\"field\")  .max(\"field\")"
            ));
        }

        private static bool TryGetActiveBattle(out BattleGameObject battle)
        {
            battle = null;
            if (!Application.isPlaying)
            {
                return false;
            }
            var brain = Turnroot.Gameplay.Brain.Brain.Instance;
            battle = brain?.battleBrain?.BattleObject;
            if (battle != null && battle.Context != null)
            {
                return true;
            }
            battle = UnityEngine.Object.FindFirstObjectByType<BattleGameObject>();
            return battle != null && battle.Context != null && battle.Brain != null;
        }

        private static ConsoleValue Evaluate(string expression, ConsoleValue root)
        {
            expression = expression?.Trim();
            if (string.IsNullOrEmpty(expression))
            {
                throw new ArgumentException("Expression is empty.");
            }
            if (!expression.StartsWith("b", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Expressions must start with b.");
            }
            if (expression.Length > 1 &&
                (char.IsLetterOrDigit(expression[1]) || expression[1] == '_'))
            {
                throw new ArgumentException("Expressions must start with b.");
            }

            var parser = new ExpressionParser(expression);
            parser.ExpectRoot();
            var value = root.Properties.TryGetValue("b", out var battleValue)
                ? battleValue
                : throw new ArgumentException("Battle root is unavailable.");

            while (!parser.AtEnd())
            {
                parser.SkipWhitespace();
                if (parser.AtEnd())
                {
                    break;
                }
                if (parser.Peek() == '.')
                {
                    parser.Advance();
                    var name = parser.ReadIdentifier();
                    parser.SkipWhitespace();
                    value = parser.Peek() == '('
                        ? ApplyMethod(value, name, parser.ReadArguments())
                        : ConsoleValue.Get(value, name);
                }
                else if (parser.Peek() == '[')
                {
                    parser.Advance();
                    parser.SkipWhitespace();
                    var bracketValue = parser.Peek() == '"'
                        ? parser.ReadString()
                        : ConsoleValue.Scalar(parser.ReadUntil(']').Trim());
                    parser.SkipWhitespace();
                    parser.Expect(']');
                    value = ConsoleValue.Get(value, bracketValue);
                }
                else
                {
                    throw new ArgumentException("Unexpected character '" + parser.Peek() + "'.");
                }
            }
            return value;
        }

        private static ConsoleValue ApplyMethod(ConsoleValue value, string methodName, List<ConsoleValue> args)
        {
            var name = NormalizeName(methodName);
            if (name == "count" || name == "length")
            {
                return ConsoleValue.Scalar(value.IsList ? value.Items.Count : value.Properties.Count);
            }
            if (name == "first")
            {
                return value.IsList && value.Items.Count > 0 ? value.Items[0] : ConsoleValue.Null();
            }
            if (name == "last")
            {
                return value.IsList && value.Items.Count > 0 ? value.Items[value.Items.Count - 1] : ConsoleValue.Null();
            }
            if (name == "names" || name == "keys")
            {
                return ConsoleValue.List(value.Properties.Keys
                    .Where(key => key != "count")
                    .Select(ConsoleValue.Scalar).ToList());
            }
            if (name == "values")
            {
                return ConsoleValue.List(value.Properties.Values.ToList());
            }
            if (name == "any")
            {
                return ConsoleValue.Scalar(value.IsList ? value.Items.Count > 0 : value.Properties.Count > 0);
            }
            if (name == "empty" || name == "is_empty")
            {
                return ConsoleValue.Scalar(value.IsList ? value.Items.Count == 0 : value.Properties.Count == 0);
            }
            if (args.Count == 1 && (name == "pluck" || name == "sum" || name == "min" || name == "max"))
            {
                return ApplyListSelector(value, name, args[0].ScalarText);
            }
            if (args.Count == 2 && name == "at")
            {
                if (!value.IsList)
                {
                    throw new ArgumentException("This method requires a list.");
                }
                var row = args[0].ScalarText;
                var col = args[1].ScalarText;
                return ConsoleValue.List(value.Items
                    .Where(item => FieldEquals(item, "row", row) && FieldEquals(item, "col", col))
                    .ToList());
            }
            if (args.Count == 1)
            {
                var argument = args[0].ScalarText;
                if (name == "byid" || name == "by_id")
                {
                    if (!value.IsList)
                    {
                        throw new ArgumentException("This method requires a list.");
                    }
                    return ConsoleValue.List(value.Items
                        .Where(item => FieldEquals(item, "id", argument))
                        .ToList());
                }
                if (name == "byspecies")
                {
                    return FilterList(value, new[] { "species", "species_name", "race" }, argument);
                }
                if (name == "byclass" || name == "by_class")
                {
                    return FilterList(value, new[] { "current_class", "class", "class_name" }, argument);
                }
                if (name == "byname" || name == "by_name")
                {
                    return FilterList(value, new[] { "name", "display_name", "full_name", "title" }, argument);
                }
                if (name == "by_type")
                {
                    return FilterList(value, new[] { "type", "type_id", "feature_type" }, argument);
                }
            }
            if (args.Count == 2 && name == "where")
            {
                return FilterList(value, new[] { NormalizeName(args[0].ScalarText) }, args[1].ScalarText);
            }
            throw new ArgumentException("Unknown method or argument count: " + methodName);
        }

        private static ConsoleValue ApplyListSelector(ConsoleValue value, string name, string fieldName)
        {
            if (!value.IsList)
            {
                throw new ArgumentException("This method requires a list.");
            }
            if (name == "pluck")
            {
                return ConsoleValue.List(value.Items
                    .Select(item => TryResolve(item, fieldName, out var field) ? field : ConsoleValue.Null())
                    .ToList());
            }
            var numbers = value.Items
                .Select(item => TryResolve(item, fieldName, out var field) ? ParseNumber(field) : null)
                .Where(number => number.HasValue)
                .Select(number => number.Value)
                .ToList();
            if (name == "sum")
            {
                return ConsoleValue.Scalar(numbers.Sum());
            }
            if (numbers.Count == 0)
            {
                return ConsoleValue.Null();
            }
            return ConsoleValue.Scalar(name == "min" ? numbers.Min() : numbers.Max());
        }

        private static double? ParseNumber(ConsoleValue value)
        {
            if (value == null || !value.IsScalar || value.ScalarText == null)
            {
                return null;
            }
            return double.TryParse(value.ScalarText, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                ? number
                : null;
        }

        private static bool FieldEquals(ConsoleValue item, string propertyName, string expected)
        {
            return TryResolve(item, propertyName, out var field) &&
                field.ScalarText != null &&
                field.ScalarText.Equals(expected, StringComparison.OrdinalIgnoreCase);
        }

        private static ConsoleValue FilterList(ConsoleValue value, IEnumerable<string> propertyNames, string argument)
        {
            if (!value.IsList)
            {
                throw new ArgumentException("This method requires a list.");
            }
            var names = propertyNames.Select(NormalizeName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var matches = new List<ConsoleValue>();
            foreach (var item in value.Items)
            {
                foreach (var name in names)
                {
                    if (TryResolve(item, name, out var field))
                    {
                        if (field.ScalarText != null &&
                            field.ScalarText.IndexOf(argument, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matches.Add(item);
                            break;
                        }
                        if (field.Properties.Count > 0 &&
                            field.Properties.TryGetValue("name", out var nestedName) &&
                            nestedName.ScalarText != null &&
                            nestedName.ScalarText.IndexOf(argument, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matches.Add(item);
                            break;
                        }
                    }
                }
            }
            return ConsoleValue.List(matches);
        }

        private static bool TryResolve(ConsoleValue value, string name, out ConsoleValue resolved)
        {
            resolved = null;
            if (value == null)
            {
                return false;
            }
            var normalized = NormalizeName(name);
            foreach (var pair in value.Properties)
            {
                if (NormalizeName(pair.Key).Equals(normalized, StringComparison.OrdinalIgnoreCase))
                {
                    resolved = pair.Value;
                    return true;
                }
            }
            return false;
        }

        private static ConsoleValue BuildBattleObject(BattleGameObject battle)
        {
            var root = ConsoleValue.Object();
            root.Set("b", BuildBattleRoot(battle));
            return root;
        }

        private static ConsoleValue BuildBattleRoot(BattleGameObject battle)
        {
            var b = ConsoleValue.Object();
            b.Set("name", battle.name);
            b.Set("active", true);
            b.Set("game_object", battle.name);
            b.Set("scene", battle.gameObject.scene.name);
            b.Set("map", BuildMap(battle.MapGrid, battle.Context));
            b.Set("context", BuildContext(battle));
            var supervisor = battle.EnemySupervisor;
            if (supervisor != null)
            {
                b.Set("enemy_supervisor", BuildEnemySupervisor(supervisor));
            }
            b.Set("battle_object", battle.name);
            b.Set("has_third_party", battle.HasThirdParty);
            b.Set("max_player_team_units", battle.MaxPlayerTeamUnits);
            b.Set("required_player_units", ConsoleValue.List(
                battle.RequiredPlayerUnits.Where(unit => unit != null).Select(BuildCharacterData).ToList()));
            b.Set("current_turn", battle.Brain?.battleBrain?.CurrentTurnNumber ?? battle.CurrentTurnCount);
            b.Set("battle_conditions", BuildConditions(battle.BattleConditions));
            return b;
        }

        private static ConsoleValue BuildContext(BattleGameObject battle)
        {
            var context = battle.Context;
            var c = ConsoleValue.Object();
            var participants = context?.Participants;
            var allies = participants?.Allies ?? new List<CharacterInstance>();
            var enemies = participants?.Enemies ?? new List<CharacterInstance>();
            var thirdParty = participants?.ThirdParty ?? new List<CharacterInstance>();
            c.Set("battle_name", battle.name);
            c.Set("required_player_units", ConsoleValue.List(
                battle.RequiredPlayerUnits.Where(unit => unit != null).Select(BuildCharacterData).ToList()));

            var conditions = BuildConditions(battle.BattleConditions);
            c.Set("conditions", conditions);
            c.Set("conditions_met", conditions.Properties.TryGetValue("met", out var met) ? met : ConsoleValue.List(new List<ConsoleValue>()));
            c.Set("met", conditions.Properties.TryGetValue("met", out met) ? met : ConsoleValue.List(new List<ConsoleValue>()));
            c.Set("conditions_unmet", conditions.Properties.TryGetValue("unmet", out var unmet) ? unmet : ConsoleValue.List(new List<ConsoleValue>()));

            c.Set("allies", BuildUnitList(allies));
            c.Set("enemies", BuildEnemyList(enemies));
            c.Set("third_party", BuildUnitList(thirdParty));
            var allUnits = allies.Concat(enemies).Concat(thirdParty).Where(unit => unit != null).Distinct().ToList();
            c.Set("units", BuildUnitsGroup(allies, enemies, thirdParty, allUnits));
            c.Set("defeated_enemies", BuildUnitList(enemies.Where(unit => unit != null && unit.IsDefeatedInCurrentBattle).ToList()));
            c.Set("defeated_units", BuildUnitList(allUnits.Where(unit => unit != null && unit.IsDefeatedInCurrentBattle).ToList()));
            c.Set("living_units", BuildUnitList(allUnits.Where(unit => unit != null && !unit.IsDefeatedInCurrentBattle).ToList()));
            c.Set("active_unit", context?.Unit?.UnitInstance != null ? BuildUnit(context.Unit.UnitInstance) : ConsoleValue.Null());
            c.Set("current_targets", BuildUnitList(participants?.GetCurrentTargets() ?? new List<CharacterInstance>()));
            c.Set("enemies_in_range", BuildUnitList(participants?.EnemiesInRange ?? new List<CharacterInstance>()));
            c.Set("allies_in_range", BuildUnitList(participants?.AlliesInRange ?? new List<CharacterInstance>()));
            c.Set("third_party_in_range", BuildUnitList(participants?.ThirdPartyInRange ?? new List<CharacterInstance>()));
            c.Set("current_turn", battle.Brain?.battleBrain?.CurrentTurnNumber ?? battle.CurrentTurnCount);
            c.Set("turn", battle.Brain?.battleBrain?.CurrentTurnNumber ?? battle.CurrentTurnCount);
            c.Set("turn_number", battle.Brain?.battleBrain?.CurrentTurnNumber ?? battle.CurrentTurnCount);
            c.Set("round", battle.Brain?.battleBrain?.CurrentTurnNumber ?? battle.CurrentTurnCount);
            c.Set("custom_data", context?.CustomData != null ? BuildDictionary(context.CustomData) : ConsoleValue.Object());

            var flags = ConsoleValue.Object();
            if (context?.Flags != null)
            {
                foreach (var property in context.Flags.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (property.GetIndexParameters().Length == 0)
                    {
                        try { flags.Set(NormalizeName(property.Name), ConsoleValue.FromObject(property.GetValue(context.Flags))); }
                        catch { }
                    }
                }
            }
            c.Set("flags", flags);
            return c;
        }

        private static ConsoleValue BuildUnitsGroup(
            List<CharacterInstance> allies,
            List<CharacterInstance> enemies,
            List<CharacterInstance> thirdParty,
            List<CharacterInstance> all)
        {
            var units = ConsoleValue.Object();
            units.Set("all", BuildUnitList(all));
            units.Set("allies", BuildUnitLookup(allies));
            units.Set("enemies", BuildUnitLookup(enemies));
            units.Set("third_party", BuildUnitLookup(thirdParty));
            return units;
        }

        private static ConsoleValue BuildUnitLookup(List<CharacterInstance> units)
        {
            var lookup = ConsoleValue.Object();
            foreach (var unit in units.Where(unit => unit != null))
            {
                var name = unit.CharacterTemplate?.DisplayName ?? unit.Id ?? "Unknown";
                lookup.Set(name, BuildUnit(unit));
                if (!string.IsNullOrEmpty(unit.Id))
                {
                    lookup.Set(unit.Id, BuildUnit(unit));
                }
            }
            lookup.Set("list", BuildUnitList(units));
            return lookup;
        }

        private static ConsoleValue BuildEnemyList(List<CharacterInstance> enemies)
        {
            var enemyRoot = ConsoleValue.Object();
            var generic = enemies.Where(unit => unit?.CharacterTemplate != null && !unit.CharacterTemplate.IsUnique).ToList();
            var unique = enemies.Where(unit => unit?.CharacterTemplate != null && unit.CharacterTemplate.IsUnique).ToList();
            var genericList = BuildUnitList(generic);
            enemyRoot.Set("all", BuildUnitList(enemies));
            enemyRoot.Set("generic", genericList);
            enemyRoot.Set("unique", BuildUnitList(unique));
            enemyRoot.Set("by_species", BuildSpeciesLookup(generic));
            enemyRoot.Set("count", enemies.Count);
            enemyRoot.Set("living", BuildUnitList(enemies.Where(unit => unit != null && !unit.IsDefeatedInCurrentBattle).ToList()));
            enemyRoot.Set("defeated", BuildUnitList(enemies.Where(unit => unit != null && unit.IsDefeatedInCurrentBattle).ToList()));
            return enemyRoot;
        }

        private static ConsoleValue BuildSpeciesLookup(List<CharacterInstance> units)
        {
            var lookup = ConsoleValue.Object();
            foreach (var group in units
                .Where(unit => unit?.CharacterTemplate?.Species != null)
                .GroupBy(unit => unit.CharacterTemplate.Species.Name ?? unit.CharacterTemplate.Species.Id)
                .OrderBy(group => group.Key))
            {
                lookup.Set(group.Key, BuildUnitList(group.ToList()));
            }
            return lookup;
        }

        private static ConsoleValue BuildUnitList(IEnumerable<CharacterInstance> units)
        {
            return ConsoleValue.List(units.Where(unit => unit != null).Select(BuildUnit).ToList());
        }

        private static ConsoleValue BuildUnit(CharacterInstance unit)
        {
            var u = ConsoleValue.Object();
            var template = unit.CharacterTemplate;
            u.Set("name", template?.DisplayName ?? unit.Id ?? "Unknown");
            u.Set("display_name", template?.DisplayName ?? unit.Id ?? "Unknown");
            u.Set("full_name", template?.FullName ?? template?.DisplayName ?? unit.Id ?? "Unknown");
            u.Set("id", unit.Id);
            u.Set("species", template?.Species?.Name ?? template?.Species?.Id ?? "Unknown");
            u.Set("is_generic", template != null && !template.IsUnique);
            u.Set("is_unique", template != null && template.IsUnique);
            u.Set("is_defeated", unit.IsDefeatedInCurrentBattle);
            u.Set("was_spawned_during_battle", unit.WasSpawnedDuringBattle);
            u.Set("is_battle_copy", unit.IsBattleCopy);
            u.Set("is_mounted", unit.IsMounted);
            u.Set("mount", unit.IsMounted ? "Mounted" : "None");
            u.Set("position", ConsoleValue.FromObject(unit.MapGridPosition));
            u.Set("row", unit.MapGridPosition.y);
            u.Set("col", unit.MapGridPosition.x);
            u.Set("level", unit.CurrentLevel);
            u.Set("exp", unit.CurrentExp);
            u.Set("current_exp", unit.CurrentExp);

            u.Set("current_class", unit.CurrentClassTemplate?.GetClassName() ?? "Unknown");
            u.Set("class", unit.CurrentClassTemplate?.GetClassName() ?? "Unknown");
            u.Set("current_class_details", BuildClass(unit.CurrentClassTemplate));
            u.Set("current_weapon", BuildItem(unit.GetEquippedWeapon()));
            u.Set("current_weapon_name", unit.GetEquippedWeapon()?.Template?.Name ?? "None");
            u.Set("equipped_weapon", BuildItem(unit.GetEquippedWeapon()));
            u.Set("current_shield", BuildItem(unit.GetEquippedShield()));
            u.Set("inventory", BuildInventory(unit.InventoryInstance));
            u.Set("hp", unit.GetBoundedStat(BoundedStatType.Health)?.Get() ?? 0);
            u.Set("hp_details", BuildBoundedStat(unit.GetBoundedStat(BoundedStatType.Health)));
            u.Set("health", unit.GetBoundedStat(BoundedStatType.Health)?.Get() ?? 0);
            u.Set("health_details", BuildBoundedStat(unit.GetBoundedStat(BoundedStatType.Health)));
            u.Set("level_exp", unit.GetBoundedStat(BoundedStatType.LevelExperience)?.Get() ?? 0);
            u.Set("level_exp_details", BuildBoundedStat(unit.GetBoundedStat(BoundedStatType.LevelExperience)));
            u.Set("class_exp", unit.GetBoundedStat(BoundedStatType.ClassExperience)?.Get() ?? 0);
            u.Set("class_exp_details", BuildBoundedStat(unit.GetBoundedStat(BoundedStatType.ClassExperience)));

            var bounded = ConsoleValue.Object();
            foreach (var type in Enum.GetValues(typeof(BoundedStatType)).Cast<BoundedStatType>())
            {
                var stat = unit.GetBoundedStat(type);
                if (stat != null)
                {
                    bounded.Set(NormalizeName(type.ToString()), BuildBoundedStat(stat));
                }
            }
            var unbounded = ConsoleValue.Object();
            foreach (var type in Enum.GetValues(typeof(UnboundedStatType)).Cast<UnboundedStatType>())
            {
                var stat = unit.GetUnboundedStat(type);
                if (stat != null)
                {
                    unbounded.Set(NormalizeName(type.ToString()), BuildUnboundedStat(stat));
                }
            }
            u.Set("bounded_stats", bounded);
            u.Set("stats", unbounded);
            u.Set("unbounded_stats", unbounded);
            u.Set("skills", BuildSkills(unit));
            u.Set("skill_instances", BuildSkillInstances(unit.SkillInstances));
            u.Set("active_status_effects", BuildStatusEffects(unit.ActiveStatusEffects));
            u.Set("status_effects", BuildStatusEffects(unit.ActiveStatusEffects));
            u.Set("turns_alive", unit.TurnsAliveThisBattle);
            u.Set("total_kills", unit.TotalKills);
            u.Set("kills", unit.TotalKills);
            u.Set("combats_this_turn", unit.CombatsThisTurn);
            u.Set("targets_attacked_this_turn", unit.TargetsAttackedThisTurnCount);
            u.Set("has_attacked_target_this_turn", unit.HasAttackedTargetThisTurn);
            u.Set("hit", unit.CurrentHit);
            u.Set("avoid", unit.CurrentAvoid);
            u.Set("critical", unit.CurrentCritical);
            u.Set("emotion", unit.CurrentEmotion.ToString());
            u.Set("last_attacker", unit.LastAttacker != null
                ? ConsoleValue.Scalar(unit.LastAttacker.CharacterTemplate?.DisplayName ?? unit.LastAttacker.Id)
                : ConsoleValue.Null());
            u.Set("last_attacked_target", unit.LastAttackedTarget != null
                ? ConsoleValue.Scalar(unit.LastAttackedTarget.CharacterTemplate?.DisplayName ?? unit.LastAttackedTarget.Id)
                : ConsoleValue.Null());
            return u;
        }

        private static ConsoleValue BuildCharacterData(CharacterData data)
        {
            var value = ConsoleValue.Object();
            if (data == null)
            {
                return value;
            }
            value.Set("name", data.DisplayName);
            value.Set("display_name", data.DisplayName);
            value.Set("full_name", data.FullName);
            value.Set("species", data.Species?.Name ?? data.Species?.Id ?? "Unknown");
            value.Set("is_unique", data.IsUnique);
            value.Set("is_enemy", data.IsEnemyOrNPC);
            value.Set("starting_class", BuildClass(data.StartingClass));
            return value;
        }

        private static ConsoleValue BuildClass(CharacterClassData data)
        {
            var value = ConsoleValue.Object();
            if (data == null)
            {
                value.Set("name", "Unknown");
                return value;
            }
            value.Set("name", data.GetClassName());
            value.Set("class_name", data.GetClassName());
            value.Set("asset_name", data.name);
            return value;
        }

        private static ConsoleValue BuildBoundedStat(BoundedCharacterStat stat)
        {
            var value = ConsoleValue.Object();
            if (stat == null)
            {
                value.Set("current", 0);
                value.Set("bonus", 0);
                value.Set("max", 0);
                value.Set("min", 0);
                value.Set("value", 0);
                return value;
            }
            value.Set("name", stat.Name);
            value.Set("display_name", stat.DisplayName);
            value.Set("description", stat.Description);
            value.Set("current", stat.GetCurrent());
            value.Set("bonus", stat.BonusInt);
            value.Set("max", stat.MaxInt);
            value.Set("min", stat.MinInt);
            value.Set("value", stat.Get());
            value.Set("ratio", stat.Ratio);
            return value;
        }

        private static ConsoleValue BuildUnboundedStat(CharacterStat stat)
        {
            var value = ConsoleValue.Object();
            if (stat == null)
            {
                value.Set("current", 0);
                value.Set("bonus", 0);
                value.Set("value", 0);
                return value;
            }
            value.Set("name", stat.Name);
            value.Set("display_name", stat.DisplayName);
            value.Set("description", stat.Description);
            value.Set("current", stat.CurrentInt);
            value.Set("bonus", stat.BonusInt);
            value.Set("value", stat.Get());
            return value;
        }

        private static ConsoleValue BuildItem(ObjectItemInstance item)
        {
            var value = ConsoleValue.Object();
            if (item?.Template == null)
            {
                value.Set("name", "None");
                value.Set("equipped", false);
                return value;
            }
            value.Set("name", item.Template.Name);
            value.Set("id", item.InstanceID);
            value.Set("template_name", item.Template.name);
            value.Set("flavor_text", item.Template.FlavorText);
            value.Set("equipped", item.IsEquipped);
            value.Set("stealable", item.Stealable);
            value.Set("current_uses", item.CurrentUses);
            value.Set("remaining_uses", item.RemainingUses);
            value.Set("slot", item.Slot);
            return value;
        }

        private static ConsoleValue BuildInventory(CharacterInventoryInstance inventory)
        {
            var value = ConsoleValue.Object();
            if (inventory == null)
            {
                value.Set("count", 0);
                value.Set("capacity", 0);
                value.Set("items", ConsoleValue.List(new List<ConsoleValue>()));
                return value;
            }
            var items = inventory.InventoryItems.Where(item => item != null).Select(BuildItem).ToList();
            value.Set("count", inventory.CurrentItemCount);
            value.Set("capacity", inventory.Capacity);
            value.Set("items", ConsoleValue.List(items));
            value.Set("equipped_weapon", inventory.IsWeaponEquipped);
            value.Set("equipped_shield", inventory.IsShieldEquipped);
            value.Set("equipped_accessory", inventory.IsAccessoryEquipped);
            return value;
        }

        private static ConsoleValue BuildSkills(CharacterInstance unit)
        {
            var skillRoot = ConsoleValue.Object();
            var all = BuildSkillInstances(unit.SkillInstances);
            skillRoot.Set("all", all);
            skillRoot.Set("active", ConsoleValue.List(unit.SkillInstances
                .Where(skill => skill != null && skill.Equipped).Select(BuildSkill).ToList()));
            skillRoot.Set("equipped", ConsoleValue.List(unit.SkillInstances
                .Where(skill => skill != null && skill.Equipped).Select(BuildSkill).ToList()));
            skillRoot.Set("ready", ConsoleValue.List(unit.SkillInstances
                .Where(skill => skill != null && skill.ReadyToFire).Select(BuildSkill).ToList()));
            skillRoot.Set("count", unit.SkillInstances?.Count ?? 0);
            return skillRoot;
        }

        private static ConsoleValue BuildSkillInstances(IEnumerable<SkillInstance> skills)
        {
            return ConsoleValue.List((skills ?? Array.Empty<SkillInstance>())
                .Where(skill => skill != null).Select(BuildSkill).ToList());
        }

        private static ConsoleValue BuildSkill(SkillInstance skill)
        {
            var value = ConsoleValue.Object();
            var name = skill?.SkillTemplate?.SkillName ?? skill?.SkillTemplate?.name ?? "Unknown";
            value.Set("name", name);
            value.Set("skill_name", name);
            value.Set("equipped", skill?.Equipped ?? false);
            value.Set("ready", skill?.ReadyToFire ?? false);
            value.Set("asset_name", skill?.SkillTemplate?.name);
            return value;
        }

        private static ConsoleValue BuildStatusEffects(IEnumerable statusEffects)
        {
            var values = new List<ConsoleValue>();
            if (statusEffects == null)
            {
                return ConsoleValue.List(values);
            }
            foreach (var effect in statusEffects)
            {
                if (effect == null)
                {
                    continue;
                }
                var value = ConsoleValue.Object();
                var type = effect.GetType();
                value.Set("name", effect.ToString());
                foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (property.GetIndexParameters().Length == 0)
                    {
                        try { value.Set(NormalizeName(property.Name), ConsoleValue.FromObject(property.GetValue(effect))); }
                        catch { }
                    }
                }
                values.Add(value);
            }
            return ConsoleValue.List(values);
        }

        private static ConsoleValue BuildEnemySupervisor(EnemySupervisor supervisor)
        {
            var value = ConsoleValue.Object();
            value.Set("difficulty", supervisor.CurrentDifficulty.ToString());
            value.Set("difficulty_multiplier", supervisor.GenericEnemyDifficultyMultiplierForThisBattle);
            var genericUnits = supervisor.EnemyInstancesByStartingPlacement == null
                ? new List<CharacterInstance>()
                : supervisor.EnemyInstancesByStartingPlacement.Values.Where(unit => unit != null).Distinct().ToList();
            var uniqueUnits = supervisor.UniqueEnemyInstancesByStartingPlacement == null
                ? new List<CharacterInstance>()
                : supervisor.UniqueEnemyInstancesByStartingPlacement.Values.Where(unit => unit != null).Distinct().ToList();
            value.Set("generic", BuildUnitList(genericUnits));
            value.Set("unique", BuildUnitList(uniqueUnits));
            value.Set("generic_count", genericUnits.Count);
            value.Set("unique_count", uniqueUnits.Count);
            return value;
        }

        private static ConsoleValue BuildMap(MapGrid map, BattleContext context)
        {
            var m = ConsoleValue.Object();
            if (map == null)
            {
                m.Set("name", "Unknown");
                m.Set("features", ConsoleValue.Object());
                m.Set("weather", ConsoleValue.Object());
                m.Set("occupied_spaces", ConsoleValue.List(new List<ConsoleValue>()));
                m.Set("points", ConsoleValue.List(new List<ConsoleValue>()));
                return m;
            }
            m.Set("name", map.MapName);
            m.Set("width", map.GridWidth);
            m.Set("height", map.GridHeight);
            m.Set("grid_scale", map.GridScale);

            var weather = ConsoleValue.Object();
            var environment = context?.EnvironmentalConditions;
            if (environment == null)
            {
                environment = map.GetComponentInParent<EnvironmentalConditions>();
            }
            if (environment != null)
            {
                weather.Set("is_raining", environment.IsRaining);
                weather.Set("is_foggy", environment.IsFoggy);
                weather.Set("is_stormy", environment.IsStormy);
                weather.Set("is_windy", environment.IsWindy);
                weather.Set("is_snowing", environment.IsSnowing);
                weather.Set("is_sunny", environment.HasSunlight);
                weather.Set("has_sunlight", environment.HasSunlight);
                weather.Set("is_very_hot", environment.IsVeryHot);
                weather.Set("is_very_cold", environment.IsVeryCold);
                weather.Set("is_night", environment.IsNight);
                weather.Set("is_sunset", environment.IsSunset);
                weather.Set("is_dawn", environment.IsDawn);
                weather.Set("is_underwater", environment.IsUnderwater);
                weather.Set("is_underground", environment.IsUnderground);
                weather.Set("is_desert", environment.IsDesert);
                weather.Set("is_rocky", environment.IsRocky);
                weather.Set("is_swampy", environment.IsSwampy);
                weather.Set("is_volcanic", environment.IsVolcanic);
            }
            else
            {
                weather.Set("is_sunny", false);
            }
            var activeWeather = weather.Properties
                .Where(pair => pair.Value.IsScalar && pair.Value.ScalarText == "true")
                .Select(pair => ConsoleValue.Scalar(pair.Key)).ToList();
            weather.Set("active", ConsoleValue.List(activeWeather));
            m.Set("weather", weather);

            var allPoints = map.GetAllGridPoints() ?? new List<MapGridPoint>();
            var features = ConsoleValue.Object();
            var featureList = allPoints
                .Where(point => point != null && point.FeatureType != MapGridPointFeature.FeatureType.None)
                .Select(BuildMapFeature).ToList();
            features.Set("all", ConsoleValue.List(featureList));
            features.Set("count", featureList.Count);
            features.Set("treasure", ConsoleValue.List(allPoints
                .Where(point => point?.FeatureType == MapGridPointFeature.FeatureType.Treasure)
                .Select(BuildMapFeature).ToList()));
            features.Set("doors", BuildDoorFeatures(allPoints));
            features.Set("warps", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Warp));
            features.Set("healing", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Healing));
            features.Set("ranged", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Ranged));
            features.Set("mechanisms", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Mechanism));
            features.Set("controls", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Control));
            features.Set("breakable", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Breakable));
            features.Set("shelters", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Shelter));
            features.Set("villages", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Village));
            features.Set("fortresses", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Fortress));
            features.Set("underground", BuildFeatureTypeList(allPoints, MapGridPointFeature.FeatureType.Underground));
            m.Set("features", features);

            var occupied = allPoints
                .Where(point => point != null && point.IsOccupied && point.CurrentInstance != null)
                .Select(point =>
                {
                    var value = ConsoleValue.Object();
                    value.Set("position", ConsoleValue.FromObject(new Vector2Int(point.Row, point.Col)));
                    value.Set("row", point.Row);
                    value.Set("col", point.Col);
                    value.Set("unit", BuildUnit(point.CurrentInstance));
                    value.Set("name", point.CurrentInstance.CharacterTemplate?.DisplayName ?? point.CurrentInstance.Id);
                    return value;
                }).ToList();
            m.Set("occupied_spaces", ConsoleValue.List(occupied));
            m.Set("occupied", ConsoleValue.List(occupied));
            m.Set("points", ConsoleValue.List(allPoints.Select(point =>
            {
                var value = ConsoleValue.Object();
                value.Set("position", ConsoleValue.FromObject(new Vector2Int(point.Row, point.Col)));
                value.Set("row", point.Row);
                value.Set("col", point.Col);
                value.Set("terrain", point.TerrainTypeId);
                value.Set("occupied", point.IsOccupied);
                value.Set("unit", point.CurrentInstance != null ? BuildUnit(point.CurrentInstance) : ConsoleValue.Null());
                value.Set("feature", point.FeatureTypeId);
                return value;
            }).ToList()));
            m.Set("spawn_points", ConsoleValue.List(map.PlayerTeamSpawnPoints
                .Select(position => ConsoleValue.FromObject(position)).ToList()));
            return m;
        }

        private static ConsoleValue BuildDoorFeatures(List<MapGridPoint> points)
        {
            var value = ConsoleValue.Object();
            value.Set("all", ConsoleValue.List(points
                .Where(point => point?.FeatureType == MapGridPointFeature.FeatureType.Door)
                .Select(BuildMapFeature).ToList()));
            value.Set("locked", ConsoleValue.List(points
                .Where(point => point?.FeatureType == MapGridPointFeature.FeatureType.Door && point.FeatureLocked)
                .Select(BuildMapFeature).ToList()));
            value.Set("unlocked", ConsoleValue.List(points
                .Where(point => point?.FeatureType == MapGridPointFeature.FeatureType.Door && !point.FeatureLocked)
                .Select(BuildMapFeature).ToList()));
            value.Set("count", points.Count(point => point?.FeatureType == MapGridPointFeature.FeatureType.Door));
            return value;
        }

        private static ConsoleValue BuildFeatureTypeList(List<MapGridPoint> points, MapGridPointFeature.FeatureType type)
        {
            return ConsoleValue.List(points.Where(point => point?.FeatureType == type).Select(BuildMapFeature).ToList());
        }

        private static ConsoleValue BuildMapFeature(MapGridPoint point)
        {
            var value = ConsoleValue.Object();
            value.Set("name", string.IsNullOrEmpty(point.FeatureName) ? point.FeatureTypeId : point.FeatureName);
            value.Set("feature_name", point.FeatureName);
            value.Set("type", point.FeatureType.ToString().ToLowerInvariant());
            value.Set("type_id", point.FeatureTypeId);
            value.Set("position", ConsoleValue.FromObject(new Vector2Int(point.Row, point.Col)));
            value.Set("row", point.Row);
            value.Set("col", point.Col);
            value.Set("locked", point.FeatureLocked);
            value.Set("unlock_item", point.UnlockItem != null ? ConsoleValue.Scalar(point.UnlockItem.Name) : ConsoleValue.Null());
            value.Set("common_item", point.FeatureCommonItem != null ? ConsoleValue.Scalar(point.FeatureCommonItem.Name) : ConsoleValue.Null());
            value.Set("rare_item", point.FeatureRareItem != null ? ConsoleValue.Scalar(point.FeatureRareItem.Name) : ConsoleValue.Null());
            var contents = ConsoleValue.Object();
            contents.Set("common", point.FeatureCommonItem != null ? ConsoleValue.Scalar(point.FeatureCommonItem.Name) : ConsoleValue.Null());
            contents.Set("rare", point.FeatureRareItem != null ? ConsoleValue.Scalar(point.FeatureRareItem.Name) : ConsoleValue.Null());
            contents.Set("unlock_item", point.UnlockItem != null ? ConsoleValue.Scalar(point.UnlockItem.Name) : ConsoleValue.Null());
            value.Set("contents", contents);
            value.Set("breakable_health", point.BreakableHealth);
            value.Set("healing_percent_per_turn", point.HealingPercentPerTurn);
            value.Set("ranged_range", point.RangedRange);
            value.Set("ranged_damage", point.RangedDamage);
            value.Set("ranged_hit", point.RangedHit);
            value.Set("warp_destinations", ConsoleValue.List(point.WarpDestinations
                .Select(destination => ConsoleValue.FromObject(destination)).ToList()));
            return value;
        }

        private static ConsoleValue BuildConditions(BattleCondition[] conditions)
        {
            var value = ConsoleValue.Object();
            var all = conditions == null
                ? new List<ConsoleValue>()
                : conditions.Where(condition => condition != null).Select(BuildCondition).ToList();
            var met = all.Where(item => item.Properties.TryGetValue("satisfied", out var satisfied) && satisfied.ScalarText == "true").ToList();
            var unmet = all.Where(item => item.Properties.TryGetValue("satisfied", out var satisfied) && satisfied.ScalarText != "true").ToList();
            value.Set("all", ConsoleValue.List(all));
            value.Set("met", ConsoleValue.List(met));
            value.Set("unmet", ConsoleValue.List(unmet));
            value.Set("count", all.Count);
            value.Set("met_count", met.Count);
            value.Set("unmet_count", unmet.Count);
            return value;
        }

        private static ConsoleValue BuildCondition(BattleCondition condition)
        {
            var value = ConsoleValue.Object();
            if (condition == null)
            {
                return value;
            }
            value.Set("name", string.IsNullOrEmpty(condition.Name) ? condition.GetType().Name : condition.Name);
            value.Set("type", condition.GetType().Name);
            value.Set("description", condition.Description);
            value.Set("satisfied", condition.IsSatisfied);
            value.Set("met", condition.IsSatisfied);
            value.Set("required_condition_names", ConsoleValue.List(
                (condition.RequiredConditionNames ?? Array.Empty<string>())
                .Select(ConsoleValue.Scalar).ToList()));
            foreach (var field in condition.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.IsInitOnly || field.IsLiteral)
                {
                    continue;
                }
                try { value.Set(NormalizeName(field.Name), ConsoleValue.FromObject(field.GetValue(condition))); }
                catch { }
            }
            return value;
        }

        private static ConsoleValue BuildDictionary(Dictionary<string, object> dictionary)
        {
            var value = ConsoleValue.Object();
            if (dictionary == null)
            {
                return value;
            }
            foreach (var pair in dictionary)
            {
                value.Set(pair.Key, ConsoleValue.FromObject(pair.Value));
            }
            return value;
        }

        private static string NormalizeName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }
            var builder = new StringBuilder();
            foreach (var character in name.Trim())
            {
                builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : '_');
            }
            return builder.ToString().Trim('_');
        }

        private sealed class ConsoleEntry
        {
            public string Command;
            public string Output;
            public ConsoleEntry(string command, string output)
            {
                Command = command;
                Output = output;
            }
        }

        private sealed class ExpressionParser
        {
            private readonly string _text;
            private int _index;

            public ExpressionParser(string text)
            {
                _text = text;
                _index = 0;
            }

            public void ExpectRoot()
            {
                SkipWhitespace();
                if (Peek() != 'b')
                {
                    throw new ArgumentException("Expressions must start with b.");
                }
                Advance();
            }

            public bool AtEnd()
            {
                SkipWhitespace();
                return _index >= _text.Length;
            }

            public char Peek() => _index < _text.Length ? _text[_index] : '\0';
            public void Advance() => _index++;

            public void SkipWhitespace()
            {
                while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                {
                    _index++;
                }
            }

            public string ReadIdentifier()
            {
                SkipWhitespace();
                var start = _index;
                while (_index < _text.Length &&
                    (char.IsLetterOrDigit(_text[_index]) || _text[_index] == '_'))
                {
                    _index++;
                }
                if (start == _index)
                {
                    throw new ArgumentException("Expected an identifier.");
                }
                return _text.Substring(start, _index - start);
            }

            public void Expect(char expected)
            {
                if (_index >= _text.Length || _text[_index] != expected)
                {
                    throw new ArgumentException("Expected '" + expected + "'.");
                }
                _index++;
            }

            public string ReadUntil(char delimiter)
            {
                var start = _index;
                while (_index < _text.Length && _text[_index] != delimiter)
                {
                    _index++;
                }
                return _text.Substring(start, _index - start);
            }

            public ConsoleValue ReadString()
            {
                Expect('"');
                var builder = new StringBuilder();
                while (_index < _text.Length)
                {
                    var character = _text[_index++];
                    if (character == '"')
                    {
                        return ConsoleValue.Scalar(builder.ToString());
                    }
                    if (character == '\\' && _index < _text.Length)
                    {
                        builder.Append(_text[_index++]);
                    }
                    else
                    {
                        builder.Append(character);
                    }
                }
                throw new ArgumentException("Unterminated string.");
            }

            public List<ConsoleValue> ReadArguments()
            {
                Expect('(');
                var arguments = new List<ConsoleValue>();
                SkipWhitespace();
                if (Peek() == ')')
                {
                    Advance();
                    return arguments;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (Peek() == '"')
                    {
                        arguments.Add(ReadString());
                    }
                    else
                    {
                        var start = _index;
                        while (_index < _text.Length && _text[_index] != ',' && _text[_index] != ')')
                        {
                            _index++;
                        }
                        arguments.Add(ConsoleValue.Scalar(_text.Substring(start, _index - start).Trim()));
                    }
                    SkipWhitespace();
                    if (Peek() == ',')
                    {
                        Advance();
                        continue;
                    }
                    Expect(')');
                    break;
                }
                return arguments;
            }
        }

        private sealed class ConsoleValue
        {
            public bool IsList { get; private set; }
            public bool IsScalar { get; private set; }
            public bool IsObject { get; private set; }
            public bool IsNull { get; private set; }
            public string ScalarText { get; private set; }
            public List<ConsoleValue> Items { get; } = new();
            public Dictionary<string, ConsoleValue> Properties { get; } =
                new(StringComparer.OrdinalIgnoreCase);

            private ConsoleValue() { }

            public static ConsoleValue Object()
            {
                return new ConsoleValue { IsObject = true };
            }

            public static ConsoleValue List(List<ConsoleValue> values)
            {
                var value = new ConsoleValue { IsList = true };
                value.Items.AddRange(values ?? new List<ConsoleValue>());
                return value;
            }

            public static ConsoleValue Scalar(object value)
            {
                if (value == null)
                {
                    return Null();
                }
                var text = value is IFormattable formattable
                    ? formattable.ToString(null, CultureInfo.InvariantCulture)
                    : value.ToString();
                if (value is bool boolValue)
                {
                    text = boolValue.ToString().ToLowerInvariant();
                }
                return new ConsoleValue { IsScalar = true, ScalarText = text };
            }

            public static ConsoleValue Null()
            {
                return new ConsoleValue { IsNull = true, ScalarText = "null" };
            }

            public static ConsoleValue FromObject(object value)
            {
                if (value == null)
                {
                    return Null();
                }
                if (value is ConsoleValue consoleValue)
                {
                    return consoleValue;
                }
                if (value is Vector2Int vector)
                {
                    var result = Object();
                    result.Set("x", vector.x);
                    result.Set("y", vector.y);
                    result.Set("row", vector.y);
                    result.Set("col", vector.x);
                    return result;
                }
                if (value is Vector2 vector2)
                {
                    var result = Object();
                    result.Set("x", vector2.x);
                    result.Set("y", vector2.y);
                    return result;
                }
                if (value is Vector3 vector3)
                {
                    var result = Object();
                    result.Set("x", vector3.x);
                    result.Set("y", vector3.y);
                    result.Set("z", vector3.z);
                    return result;
                }
                if (value is IEnumerable enumerable && value is not string)
                {
                    var values = new List<ConsoleValue>();
                    foreach (var item in enumerable)
                    {
                        values.Add(FromObject(item));
                    }
                    return List(values);
                }
                return Scalar(value);
            }

            public void Set(string name, object value)
            {
                Properties[NormalizeName(name)] = value is ConsoleValue consoleValue
                    ? consoleValue
                    : FromObject(value);
            }

            public void Set(string name, ConsoleValue value)
            {
                Properties[NormalizeName(name)] = value ?? Null();
            }

            public static ConsoleValue Get(ConsoleValue value, string name)
            {
                var normalized = NormalizeName(name);
                foreach (var pair in value.Properties)
                {
                    if (NormalizeName(pair.Key).Equals(normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        return pair.Value;
                    }
                }
                if (value.IsList && (normalized == "count" || normalized == "length"))
                {
                    return Scalar(value.Items.Count);
                }
                throw new ArgumentException("Unknown property: " + name);
            }

            public static ConsoleValue Get(ConsoleValue value, ConsoleValue index)
            {
                if (value.IsList)
                {
                    if (int.TryParse(index.ScalarText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
                    {
                        if (i < 0)
                        {
                            i = value.Items.Count + i;
                        }
                        if (i >= 0 && i < value.Items.Count)
                        {
                            return value.Items[i];
                        }
                        throw new ArgumentException("List index out of range: " + i);
                    }
                }
                if (value.IsObject)
                {
                    var key = NormalizeName(index.ScalarText);
                    foreach (var pair in value.Properties)
                    {
                        if (NormalizeName(pair.Key).Equals(key, StringComparison.OrdinalIgnoreCase))
                        {
                            return pair.Value;
                        }
                    }
                }
                throw new ArgumentException("Invalid bracket access: " + index.ScalarText);
            }

            public static string Format(ConsoleValue value)
            {
                if (value == null)
                {
                    return "null";
                }
                if (value.IsScalar)
                {
                    return value.ScalarText;
                }
                if (value.IsNull)
                {
                    return "null";
                }
                var builder = new StringBuilder();
                FormatValue(value, builder, 0);
                return builder.ToString();
            }

            private static void FormatValue(ConsoleValue value, StringBuilder builder, int indent)
            {
                var indentation = new string(' ', indent);
                if (value.IsList)
                {
                    if (value.Items.Count == 0)
                    {
                        builder.Append("[]");
                        return;
                    }
                    builder.Append("[");
                    if (value.Items.All(item => item.IsScalar))
                    {
                        builder.Append(string.Join(", ", value.Items.Select(item =>
                            item.IsNull ? "null" : QuoteIfString(item.ScalarText))));
                        builder.Append("]");
                        return;
                    }
                    builder.AppendLine();
                    for (var i = 0; i < value.Items.Count; i++)
                    {
                        builder.Append(new string(' ', indent + 2));
                        FormatValue(value.Items[i], builder, indent + 2);
                        if (i < value.Items.Count - 1)
                        {
                            builder.Append(',');
                        }
                        builder.AppendLine();
                    }
                    builder.Append(indentation).Append(']');
                }
                else if (value.IsObject)
                {
                    if (value.Properties.Count == 0)
                    {
                        builder.Append("{}");
                        return;
                    }
                    builder.Append("{");
                    builder.AppendLine();
                    var index = 0;
                    foreach (var pair in value.Properties)
                    {
                        builder.Append(new string(' ', indent + 2));
                        builder.Append(EscapeJson(pair.Key)).Append(": ");
                        FormatValue(pair.Value, builder, indent + 2);
                        if (++index < value.Properties.Count)
                        {
                            builder.Append(',');
                        }
                        builder.AppendLine();
                    }
                    builder.Append(indentation).Append('}');
                }
                else
                {
                    builder.Append(value.IsNull ? "null" : QuoteIfString(value.ScalarText));
                }
            }

            private static string QuoteIfString(string text)
            {
                if (text == null)
                {
                    return "null";
                }
                if (bool.TryParse(text, out _) ||
                    int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
                    float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    return text;
                }
                return EscapeJson(text);
            }

            private static string EscapeJson(string text)
            {
                return "\"" + (text ?? string.Empty)
                    .Replace("\\", "\\\\")
                    .Replace("\"", "\\\"")
                    .Replace("\r", "\\r")
                    .Replace("\n", "\\n") + "\"";
            }
        }
    }
}
