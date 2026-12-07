using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FellFromPlatform : MonoBehaviour
{
    public GameObject spawn;
    public void OnTriggerEnter(Collider other)
    {
        other.gameObject.transform.position = spawn.transform.position;
    }
}
