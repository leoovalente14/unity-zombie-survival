using UnityEngine;

namespace ZombieSurvival.Building
{
    /// <summary>Caixas de colisão de cada peça. Os modelos seguem as mesmas medidas (modelar_construcao.py).</summary>
    public static class PieceShapes
    {
        public const float Wall = 0.2f;
        public const float DoorWidth = 1.2f;
        public const float DoorHeight = 2.05f;
        /// <summary>Da dobradiça (origem do modelo da porta) ao meio do vão. O modelo se estende para -X.</summary>
        public static readonly Vector3 Hinge = new Vector3(DoorWidth * 0.5f, 0f, 0f);
        private const float Cell = BuildingModel.Cell;
        private const float H = BuildingModel.Height;

        /// <summary>Cria os colisores da peça no objeto.</summary>
        public static void AddColliders(GameObject go, PieceKind kind)
        {
            const float side = (Cell - DoorWidth) * 0.5f, sideX = (Cell + DoorWidth) * 0.25f;
            switch (kind)
            {
                case PieceKind.Fundacao:
                    Box(go, new Vector3(0f, -0.5f, 0f), new Vector3(Cell, 1f, Cell));
                    break;
                case PieceKind.Parede:
                    Box(go, new Vector3(0f, H * 0.5f, 0f), new Vector3(Cell, H, Wall));
                    break;
                case PieceKind.ParedePorta:
                    Box(go, new Vector3(-sideX, H * 0.5f, 0f), new Vector3(side, H, Wall));
                    Box(go, new Vector3(sideX, H * 0.5f, 0f), new Vector3(side, H, Wall));
                    Box(go, new Vector3(0f, (DoorHeight + H) * 0.5f, 0f), new Vector3(DoorWidth, H - DoorHeight, Wall));
                    break;
                case PieceKind.ParedeJanela:
                    Box(go, new Vector3(-sideX, H * 0.5f, 0f), new Vector3(side, H, Wall));
                    Box(go, new Vector3(sideX, H * 0.5f, 0f), new Vector3(side, H, Wall));
                    Box(go, new Vector3(0f, 0.5f, 0f), new Vector3(DoorWidth, 1f, Wall));
                    Box(go, new Vector3(0f, (2f + H) * 0.5f, 0f), new Vector3(DoorWidth, H - 2f, Wall));
                    break;
                case PieceKind.Piso:
                    Box(go, new Vector3(0f, -0.1f, 0f), new Vector3(Cell, 0.2f, Cell));
                    break;
                case PieceKind.Escada:
                    // Rampa lisa: o jogador sobe sem tropeçar nos degraus do modelo.
                    GameObject ramp = new GameObject("Rampa");
                    ramp.transform.SetParent(go.transform, false);
                    ramp.transform.localPosition = new Vector3(0f, H * 0.5f, 0f);
                    ramp.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(H, Cell) * Mathf.Rad2Deg, 0f, 0f);
                    Box(ramp, new Vector3(0f, -0.06f, 0f), new Vector3(1.6f, 0.12f, Mathf.Sqrt(H * H + Cell * Cell)));
                    break;
                case PieceKind.Porta:
                    Box(go, new Vector3(-DoorWidth * 0.5f, DoorHeight * 0.5f, 0f), new Vector3(DoorWidth, DoorHeight, 0.1f)); // origem na dobradiça
                    break;
            }
        }

        private static void Box(GameObject go, Vector3 center, Vector3 size)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        /// <summary>Espaço que precisa estar livre para a peça entrar (em relação a ela). A porta não precisa de nada.</summary>
        public static bool TryGetFreeSpace(PieceKind kind, out Vector3 center, out Vector3 size)
        {
            center = new Vector3(0f, H * 0.5f, 0f);
            switch (kind)
            {
                case PieceKind.Fundacao:
                    center = new Vector3(0f, 0.75f, 0f);
                    size = new Vector3(Cell - 0.1f, 1.3f, Cell - 0.1f);
                    return true;
                case PieceKind.Piso:
                    center = new Vector3(0f, -0.1f, 0f);
                    size = new Vector3(Cell - 0.3f, 0.15f, Cell - 0.3f);
                    return true;
                case PieceKind.Escada:
                    size = new Vector3(1.5f, H - 0.3f, Cell - 0.3f);
                    return true;
                case PieceKind.Porta:
                    size = Vector3.zero;
                    return false;
                default:
                    size = new Vector3(Cell - 0.3f, H - 0.3f, Wall - 0.05f);
                    return true;
            }
        }
    }
}
