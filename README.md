# unity-zombie-survival

Jogo de sobrevivência zumbi em low poly (inspiração: Unturned / Surroundead).

- **Engine:** Unity 6.7 LTS (`6000.7.0f1`) com **URP**
- **Rede:** [FishNet](https://github.com/FirstGearGames/FishNet) 4.7.5 (single player roda como *host* local; pronto para multiplayer)
- **Controles:** Input System (novo)

## Estrutura

```
Assets/_Project/          <- tudo que é nosso fica aqui
  Art/                    modelos, texturas, áudio (vazio por enquanto)
  Data/                   ScriptableObjects com números do jogo (ex.: MovementSettings)
  Materials/              materiais
  Prefabs/                prefabs (ex.: Jogador)
  Scenes/                 cenas (ex.: Teste_Movimento)
  Settings/               configurações do URP
  Scripts/Runtime/        código do jogo (assembly ZombieSurvival.Runtime)
    Player/               movimento e câmera do jogador
    Networking/           inicialização da rede
  Scripts/Editor/         ferramentas do editor (assembly ZombieSurvival.Editor)
Packages/
  manifest.json           pacotes do Unity
  com.firstgeargames.fishnet/  FishNet embutido (não precisa de Git instalado)
```

## Regras de arquitetura

1. **Lógica separada da apresentação.** Ex.: `MovementLogic` é C# puro (regras do movimento);
   `PlayerMotor` liga a lógica à rede e à física; `PlayerCameraRig` e `PlayerBodyVisual` só mostram.
2. **Jogador pede, servidor decide.** O cliente envia o que apertou (`[Replicate]`), o servidor simula e
   devolve o estado oficial (`[Reconcile]`). O cliente prevê localmente para não sentir atraso.
3. **Dados em ScriptableObjects** (ex.: `Data/MovementSettings.asset`), ajustáveis no Inspector.
4. **Um sistema por vez**, cada um com cena de teste e teste de aceitação.

## Sistema 1: movimento do jogador

| Ação | Teclado/mouse | Controle |
|---|---|---|
| Andar | W A S D | analógico esquerdo |
| Olhar | mouse | analógico direito |
| Correr (só para frente) | Shift esquerdo (segurar) | apertar analógico esquerdo |
| Pular | Espaço | A / X |
| Agachar | C (liga/desliga) ou Ctrl esquerdo (segurar) | B / Círculo |
| 1ª / 3ª pessoa | V | Select / Share |
| Soltar o mouse | Esc (clique na tela para prender de novo) | |

### Montar a cena de teste

No Unity: menu **Zombie Survival > Montar cena de teste de movimento**. O script cria o pipeline URP,
os materiais, o prefab `Jogador`, a cena `Teste_Movimento` e a coloca na lista de Build.
Depois é só apertar Play.
