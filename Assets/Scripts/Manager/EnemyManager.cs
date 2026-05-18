using UnityEngine;

public class EnemyManager : MonoBehaviour
{
    public PlayerHealth playerHealth;
    public float spawnTime = 3f;

    [SerializeField]
    EnemyFactory factory;
    IFactory Factory
    {
        get
        {
            return factory as IFactory;
        }
    }

    void Start()
    {
        //Mengeksekusi fungs Spawn setiap beberapa detik sesuai dengan nilai spawnTime
        InvokeRepeating("Spawn", spawnTime, spawnTime);
    }


    void Spawn()
    {
        //Jika player telah mati maka tidak membuat enemy baru
        if (playerHealth == null || playerHealth.currentHealth <= 0f)
        {
            return;
        }

        if (factory == null) return;

        //Mendapatkan nilai random berdasarkan jumlah prefab yang tersedia
        int spawnEnemy = Random.Range(0, factory.enemyPrefab.Length);

        //Memduplikasi enemy
        factory.FactoryMethod(spawnEnemy);
    }
}