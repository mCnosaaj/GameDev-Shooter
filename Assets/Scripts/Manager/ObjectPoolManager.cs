using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class ObjectPoolManager : MonoBehaviour
{
    private static ObjectPoolManager instance;

    private readonly Dictionary<GameObject, Queue<GameObject>> pools = new Dictionary<GameObject, Queue<GameObject>>();

    private static ObjectPoolManager Instance
    {
        get
        {
            if (instance != null)
            {
                return instance;
            }

            GameObject poolObject = new GameObject("ObjectPoolManager");
            instance = poolObject.AddComponent<ObjectPoolManager>();
            DontDestroyOnLoad(poolObject);
            return instance;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
        {
            return null;
        }

        return Instance.SpawnInternal(prefab, position, rotation);
    }

    public static void Release(GameObject pooledObject)
    {
        if (pooledObject == null)
        {
            return;
        }

        ObjectPoolToken token = pooledObject.GetComponent<ObjectPoolToken>();
        if (token == null || token.prefab == null)
        {
            Destroy(pooledObject);
            return;
        }

        Instance.ReleaseInternal(pooledObject, token.prefab);
    }

    public static void ReleaseAfter(GameObject pooledObject, float delay)
    {
        if (pooledObject == null)
        {
            return;
        }

        if (delay <= 0f)
        {
            Release(pooledObject);
            return;
        }

        Instance.StartCoroutine(ReleaseAfterRoutine(pooledObject, delay));
    }

    private static IEnumerator ReleaseAfterRoutine(GameObject pooledObject, float delay)
    {
        yield return new WaitForSeconds(delay);
        Release(pooledObject);
    }

    private GameObject SpawnInternal(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (!pools.TryGetValue(prefab, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            pools.Add(prefab, pool);
        }

        GameObject pooledObject = null;
        while (pool.Count > 0 && pooledObject == null)
        {
            pooledObject = pool.Dequeue();
        }

        if (pooledObject == null)
        {
            pooledObject = Instantiate(prefab);
            ObjectPoolToken token = pooledObject.GetComponent<ObjectPoolToken>();
            if (token == null)
            {
                token = pooledObject.AddComponent<ObjectPoolToken>();
            }

            token.prefab = prefab;
        }

        pooledObject.transform.SetPositionAndRotation(position, rotation);
        pooledObject.SetActive(true);
        return pooledObject;
    }

    private void ReleaseInternal(GameObject pooledObject, GameObject prefab)
    {
        if (pooledObject == null || prefab == null || !pooledObject.activeSelf)
        {
            return;
        }

        pooledObject.SetActive(false);

        if (!pools.TryGetValue(prefab, out Queue<GameObject> pool))
        {
            pool = new Queue<GameObject>();
            pools.Add(prefab, pool);
        }

        pool.Enqueue(pooledObject);
    }
}
