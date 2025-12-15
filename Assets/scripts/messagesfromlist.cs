using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.Events;

public class ShowMessagesFromList : MonoBehaviour
{
    public string[] messages;
    public TextMeshProUGUI textField;
    public UnityEvent OnComplete;

    private int index = 0;

    void Start()
    {
        if (messages.Length > 0)
        {
            textField.text = messages[0];
        }
    }

    public void NextMessage()
    {
        index++;

        if (index < messages.Length)
        {
            textField.text = messages[index];
        }
        else
        {
            OnComplete.Invoke();
        }
    }
}

