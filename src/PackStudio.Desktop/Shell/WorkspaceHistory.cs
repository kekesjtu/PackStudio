using Newtonsoft.Json.Linq;
using PackStudio.Core;

namespace PackStudio.Desktop;

public sealed partial class Workspace
{
    // 将改动前的数据与方案原位交换。同一个动作既能撤销也能重做，
    // 只有被修改的字段才占用历史空间，普通输入无需复制焊球名单或整个方案。
    sealed record Edit(string Path, string Label, Action Swap, string[] Fields, int Rows);
    readonly List<Edit> history = [];
    int cursor, retainedRows;
    string? typingPath;

    public bool CanUndo => cursor > 0;
    public bool CanRedo => cursor < history.Count;
    public string UndoHint => CanUndo ? $"撤销「{history[cursor - 1].Label}」 (Ctrl+Z)" : "撤销 (Ctrl+Z)";
    public string RedoHint => CanRedo ? $"重做「{history[cursor].Label}」 (Ctrl+Y)" : "重做 (Ctrl+Y)";
    internal event Action<string, string[]>? EditRestored;

    internal void FinishTyping() => typingPath = null;

    void NotifyHistory()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoHint));
        OnPropertyChanged(nameof(RedoHint));
    }

    void ResetHistory()
    {
        history.Clear();
        cursor = retainedRows = 0;
        FinishTyping();
        NotifyHistory();
    }

    void Record(string path, string label, Action swap, bool typing = false, string[]? fields = null, int rows = 0)
    {
        if (!typing || path != typingPath)
        {
            while (history.Count > cursor)
            {
                retainedRows -= history[^1].Rows;
                history.RemoveAt(history.Count - 1);
            }
            history.Add(new(path, label, swap, fields ?? [], rows));
            retainedRows += rows;
            // 限制大型坐标表和矩阵的保留量，至少保留最近一次操作。
            while (history.Count > 1 && (history.Count > 100 || retainedRows > 250_000))
            {
                retainedRows -= history[0].Rows;
                history.RemoveAt(0);
            }
            cursor = history.Count;
            NotifyHistory();
        }
        typingPath = typing ? path : null;
        Dirty();
    }

    public void Undo()
    {
        if (CanUndo) Restore(history[--cursor], "撤销");
    }

    public void Redo()
    {
        if (CanRedo) Restore(history[cursor++], "重做");
    }

    void Restore(Edit edit, string operation)
    {
        FinishTyping();
        edit.Swap();
        Dirty();
        NotifyHistory();
        Status = $"已{operation}「{edit.Label}」，请重新生成模型。";
        EditRestored?.Invoke(edit.Path, edit.Fields);
    }

    internal string[] SetParameters(string path, Dictionary<string, JToken> changes, bool typing = false, string? label = null)
    {
        var values = Document.Values;
        var keys = changes.Keys.Where(k => !JToken.DeepEquals(values[k], changes[k])).ToArray();
        if (keys.Length == 0) return [];
        var saved = new JToken?[keys.Length];
        int rows = 0;
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            saved[i] = values[key];
            rows += Math.Max((saved[i] as JArray)?.Count ?? 0, (changes[key] as JArray)?.Count ?? 0);
            values[key] = changes[key];
        }

        void Swap()
        {
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                var current = values[key];
                if (saved[i] == null) values.Remove(key);
                else values[key] = saved[i];
                saved[i] = current;
            }
        }

        label ??= Template.Fields.FirstOrDefault(f => f["key"].Text() == path)?["label"].Text() ?? "修改参数";
        Record(path, label, Swap, typing, keys, rows);
        return keys;
    }

    public void Rename(string value) => Rename(value, false);

    void Rename(string value, bool typing)
    {
        string previous = Document.Name;
        if (previous == value) return;
        Document.Name = value;
        OnPropertyChanged(nameof(DesignName));
        Record("Name", "设计名称", () =>
        {
            (Document.Name, previous) = (previous, Document.Name);
            OnPropertyChanged(nameof(DesignName));
        }, typing);
    }

    internal void AssignMaterial(string group, string id)
    {
        var assignments = Document.MaterialAssignments;
        string? previous = assignments.GetValueOrDefault(group);
        if (previous == id) return;
        assignments[group] = id;
        Record("MaterialAssignments." + group, "组件选材", () =>
        {
            string? current = assignments.GetValueOrDefault(group);
            if (previous == null) assignments.Remove(group);
            else assignments[group] = previous;
            previous = current;
        });
    }

    internal void EditMaterial(string id, string label, Action<ProjectDocument> apply)
    {
        var previous = Document.CustomMaterials.ToList();
        apply(Document);
        if (previous.SequenceEqual(Document.CustomMaterials)) return;
        Record("CustomMaterials." + id, label, () =>
            (Document.CustomMaterials, previous) = (previous, Document.CustomMaterials));
    }
}
