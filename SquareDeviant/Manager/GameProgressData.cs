using System;
using System.Collections.Generic;

/// <summary>
/// GameMaster がJSONへシリアライズ/デシリアライズして永続化するためのDTO
/// </summary>
[Serializable]
public class GameProgressData
{

    public List<string> clearedStages = new List<string>();


    public SerializableDictionary<string, float> bestClearTimes = new SerializableDictionary<string, float>();


    public List<string> unlockedElements = new List<string>();


    public List<string> achievementIds = new List<string>();


    public int storyChapter = 0;

    public string storyCheckpointId = string.Empty;
}

// JSON対応の辞書ラッパー（Unity の JsonUtility は Dictionary 非対応のため）

[Serializable]
public class SerializableDictionary<TKey, TValue>
{
    [Serializable]
    public struct Entry
    {
        public TKey key;
        public TValue value;
    }

    public List<Entry> entries = new List<Entry>();

    public bool TryGetValue(TKey key, out TValue value)
    {
        foreach (var e in entries)
        {
            if (EqualityComparer<TKey>.Default.Equals(e.key, key))
            {
                value = e.value;
                return true;
            }
        }
        value = default;
        return false;
    }

    public void Set(TKey key, TValue value)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (EqualityComparer<TKey>.Default.Equals(entries[i].key, key))
            {
                entries[i] = new Entry { key = key, value = value };
                return;
            }
        }
        entries.Add(new Entry { key = key, value = value });
    }
}
