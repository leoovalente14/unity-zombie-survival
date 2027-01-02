using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Building
{
    /// <summary>
    /// Armário da base: o terreno em volta é de quem colocou. Outros jogadores não constroem ali.
    /// Zumbis não nascem nesse terreno, nem encostados em construção nenhuma.
    /// </summary>
    [RequireComponent(typeof(Placeable))]
    public sealed class Territory : MonoBehaviour
    {
        private const float BuildingMargin = 6f;
        private static readonly List<Territory> All = new List<Territory>();

        [SerializeField] private BuildingSettings settings;

        private Placeable _placeable;

        private void Awake() => _placeable = GetComponent<Placeable>();
        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private bool Covers(Vector3 point) => (point - transform.position).sqrMagnitude <= settings.territoryRadius * settings.territoryRadius;

        /// <summary>(Servidor) este jogador pode construir aqui?</summary>
        public static bool Allows(string playerKey, Vector3 point) => !All.Exists(t => t.Covers(point) && t._placeable.ServerOwner != playerKey);

        public static bool KeepsZombiesAway(Vector3 point) => All.Exists(t => t.Covers(point)) || Building.IsNear(point, BuildingMargin);
    }
}
