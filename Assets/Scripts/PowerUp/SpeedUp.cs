using UnityEngine;

public class SpeedUp : PowerUp
{
    GameObject player;
    PlayerMovement playerMovement;
    public AudioSource speedUpAudio;

    public override void Awake()
    {
        //Mencari tag "Player"
        player = GameObject.FindGameObjectWithTag("Player");

        //Komponen player movement
        if (player != null) playerMovement = player.GetComponent<PlayerMovement>();
    }

    //Check object masuk kedalam trigger
    public override void OnTriggerEnter(Collider other)
    {
        //Set player in range
        float dist = Vector3.Distance(other.transform.position, transform.position);
        if ((other.CompareTag("Player")) && (dist < 1.5f) && playerMovement != null)
        {
            playerMovement.SpeedUp();
            if (speedUpAudio != null && speedUpAudio.clip != null) AudioSource.PlayClipAtPoint(speedUpAudio.clip, transform.position);
            ObjectPoolManager.Release(gameObject);
        }
    }
}
