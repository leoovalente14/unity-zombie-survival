using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Avisos de sangramento no meio da tela (apresentação pura): feriu, piorou, estancou, infeccionou.
    /// O ícone com a gravidade aparece na StatusHud (o PlayerBleeding informa por IStatusSource).
    /// </summary>
    public sealed class BleedingHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 5f;

        private Text _notice;
        private float _noticeTimer;

        private void Awake()
        {
            _notice = UiFactory.Text("Aviso_Sangramento", transform, Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter);
            UiFactory.Center(_notice.rectTransform, new Vector2(1000f, 40f), new Vector2(0f, 320f));
            _notice.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        private void OnEnable() => PlayerBleeding.Notice += ShowNotice;
        private void OnDisable() => PlayerBleeding.Notice -= ShowNotice;

        private void Update()
        {
            // Na tela de morte o aviso ("use uma bandagem") não serve mais.
            if (PlayerVitals.Local != null && PlayerVitals.Local.IsDead)
            {
                _notice.text = string.Empty;
                _noticeTimer = 0f;
                return;
            }
            if (_noticeTimer <= 0f)
                return;
            _noticeTimer -= Time.deltaTime;
            if (PlayerVitals.Local != null && PlayerVitals.Local.IsDead)
                _noticeTimer = 0f; // não fica na tela de morte
            if (_noticeTimer <= 0f)
                _notice.text = string.Empty;
        }

        private void ShowNotice(string message, bool good)
        {
            _notice.text = message;
            _notice.color = good ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.45f, 0.4f);
            _noticeTimer = noticeSeconds;
        }
    }
}
