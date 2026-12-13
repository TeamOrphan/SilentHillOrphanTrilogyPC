using System.Collections.Generic;

namespace SilentHillPort.Orphan3
{
    // Keep localization identity at enqueue time. Never infer IDs from translated text.
    public sealed class Orphan3MessageQueue
    {
        private sealed class Entry
        {
            public string Text;
            public int LocalizationIndex;
        }
        private readonly Queue<Entry> entries = new Queue<Entry>();
        public int Count => entries.Count;
        public int LocalizationIndex => Count == 0 ? -1 : entries.Peek().LocalizationIndex;
        public long Revision { get; private set; }

        public void Enqueue(string text, int localizationIndex = -1)
        {
            if (Count == 0) Revision++;
            entries.Enqueue(new Entry { Text = text, LocalizationIndex = localizationIndex });
        }

        public string Peek() => entries.Peek().Text;
        public string Dequeue()
        {
            string text = entries.Dequeue().Text;
            Revision++;
            return text;
        }

        public void Clear()
        {
            entries.Clear();
            Revision++;
        }
    }
}
