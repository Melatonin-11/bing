using UnityEngine;

public class SimpleDeathZone : MonoBehaviour
{
    [Tooltip("进入此区域的物体会被销毁")]
    public string[] destroyableTags = { "X", "O", "Puck", "Enemy", "Bullet" };

    void OnTriggerEnter(Collider other)
    {
        foreach (string tag in destroyableTags)
        {
            if (other.CompareTag(tag))
            {
                Destroy(other.gameObject);
                break;
            }
        }
    }
}