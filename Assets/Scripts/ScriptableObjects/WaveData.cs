using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct TroopSpawnData {
    public TroopData Data;
    public float spawnTime;
}

[CreateAssetMenu(fileName = "WaveData", menuName = "Scriptable Objects/WaveData")]
public class WaveData : ScriptableObject {
    [SerializeField] private int waveNumber;
    [SerializeField] private List<TroopSpawnData> spawnList;
    [SerializeField] private bool isBossWave;
    [SerializeField] private GameObject bossPrefab;

    public int WaveNumber => waveNumber;
    public List<TroopSpawnData> SpawnList => spawnList;
    public bool IsBossWave => isBossWave;
    public GameObject BossPrefab => bossPrefab;
}
