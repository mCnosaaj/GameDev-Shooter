using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PowerUpFactory : MonoBehaviour, IFactory
{
    [SerializeField]
    public GameObject[] powerUp;
    public Transform[] spawnPoints;
    public bool useObjectPooling = true;

    public GameObject FactoryMethod(int tag)
    {
        if (powerUp == null || powerUp.Length == 0 || spawnPoints == null || spawnPoints.Length == 0)
        {
            return null;
        }

        int powerUpIdx = Random.Range(0, powerUp.Length);
        int spawnIndex = Mathf.Clamp(tag, 0, spawnPoints.Length - 1);
        GameObject powerUpObject = useObjectPooling
            ? ObjectPoolManager.Spawn(powerUp[powerUpIdx], spawnPoints[spawnIndex].position, spawnPoints[spawnIndex].rotation)
            : Instantiate(powerUp[powerUpIdx], spawnPoints[spawnIndex].position, spawnPoints[spawnIndex].rotation);

        return powerUpObject;
    }
}
