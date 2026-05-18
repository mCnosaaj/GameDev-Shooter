using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyFactory : MonoBehaviour, IFactory
{
    [SerializeField]
    public GameObject[] enemyPrefab;
    public Transform[] spawnPoints;

    public GameObject FactoryMethod(int tag)
    {
        if (enemyPrefab == null || enemyPrefab.Length == 0) return null;
        
        // Clamp tag to available prefabs
        tag = Mathf.Clamp(tag, 0, enemyPrefab.Length - 1);
        
        // Use tag for spawn point if available, otherwise use index 0 or identity
        Vector3 pos = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int spawnIndex = Mathf.Min(tag, spawnPoints.Length - 1);
            pos = spawnPoints[spawnIndex].position;
            rot = spawnPoints[spawnIndex].rotation;
        }

        GameObject enemy = Instantiate(enemyPrefab[tag], pos, rot);
        return enemy;
    }
}
