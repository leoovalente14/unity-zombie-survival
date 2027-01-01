using UnityEngine;
using ZombieSurvival.World;

namespace ZombieSurvival.UI
{
    /// <summary>Avisa quando anoitece e amanhece. A hora aparece no inventário.</summary>
    public sealed class ClockHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 4f;

        private void OnEnable() => DayNightCycle.NightChanged += OnNightChanged;

        private void OnDisable() => DayNightCycle.NightChanged -= OnNightChanged;

        private void OnNightChanged(bool night) =>
            NoticeHud.Show(night ? "Anoiteceu. Os zumbis enxergam menos, mas correm mais rápido." : "Amanheceu.",
                new Color(0.75f, 0.85f, 1f), noticeSeconds);
    }
}
