using UnityEngine;
using ZombieSurvival.Bleeding;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Avisos de sangramento (apresentação pura): feriu, piorou, estancou, infeccionou.
    /// O ícone aparece na StatusHud (o PlayerBleeding informa por IStatusSource).
    /// </summary>
    public sealed class BleedingHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 5f;

        private void OnEnable() => PlayerBleeding.Notice += ShowNotice;
        private void OnDisable() => PlayerBleeding.Notice -= ShowNotice;

        private void ShowNotice(string message, bool good) =>
            NoticeHud.Show(message, good ? NoticeHud.Good : NoticeHud.Bad, noticeSeconds);
    }
}
