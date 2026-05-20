using UnityEngine;

public class Healing : PowerUp
{
    GameObject player;
    PlayerHealth playerHealth;
    public AudioSource healingAudio;

    public override void Awake()
    {
        //Mencari tag "Player"
        player = GameObject.FindGameObjectWithTag("Player");

        //Komponen player health
        if (player != null) playerHealth = player.GetComponent<PlayerHealth>();
    }

    //Check object masuk kedalam trigger
    public override void OnTriggerEnter(Collider other)
    {
        //Set player in range
        float dist = Vector3.Distance(other.transform.position, transform.position);
        if ((other.CompareTag("Player")) && (dist < 1.5f) && playerHealth != null)
        {
            playerHealth.Healing();
            if (healingAudio != null && healingAudio.clip != null) AudioSource.PlayClipAtPoint(healingAudio.clip, transform.position);
            ObjectPoolManager.Release(gameObject);
        }
    }
}
