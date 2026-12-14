using UnityEngine;

[CreateAssetMenu(menuName = "Team Building/Notifications")]
public sealed class NotificationScheduleAsset : ScriptableObject
{
    [System.Serializable]
    public struct Ping
    {
        public float seconds;
        public string message;
    }
    public Ping[] schedule;
    public string opening, secret;
}
