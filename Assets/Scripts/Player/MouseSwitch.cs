using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MouseSwitch : MonoBehaviour
{
    private bool isLocked = true;
    void Start()
    {
        //Cursor.lockState = CursorLockMode.Locked;
    }
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            if (isLocked) Cursor.lockState = CursorLockMode.None;
            else Cursor.lockState = CursorLockMode.Locked;

            isLocked = !isLocked;
        }
    }
}
