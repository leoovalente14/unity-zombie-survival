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
    Vitals/               vida, fome, sede e stamina
    Items/                inventário em grade, mochilas, peso
    Interaction/          tecla E e itens no chão
    Loot/                 tabelas de loot e pontos que reaparecem
    Zombies/              IA dos zumbis, spawner e NavMesh
    Combat/               corpo a corpo
    Noise/                barulho que atrai zumbis
    Persistence/          morte, renascimento e salvamento
    Debugging/            atalhos de teste
    UI/                   HUD e tela do inventário
    Networking/           inicialização da rede
  Scripts/Editor/         ferramentas do editor (assembly ZombieSurvival.Editor)
  Tests/Editor/           testes automáticos (Window > General > Test Runner > EditMode)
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

## Sistema 2: vida, fome, sede, stamina e HUD

- **Vida, fome e sede** (`PlayerVitals` + `VitalsLogic`): só o servidor muda os valores; o cliente só lê para a HUD.
  Fome e sede caem com o tempo (2x mais rápido correndo); zeradas, tiram vida. Com as duas acima de 60% e
  10 s sem levar dano, a vida regenera. Números em `Data/VitalsSettings.asset`.
- **Stamina** (`StaminaLogic`): correr e pular gastam; zerou = exausto, só volta a correr com 30.
  Fica dentro do estado do movimento porque o cliente precisa prever a corrida. Números em `Data/StaminaSettings.asset`.
- **HUD** (`VitalsHud` + `StatusHud`): só ícones no canto inferior esquerdo, que esvaziam e ficam amarelos e vermelhos; os números ficam no inventário. H mostra os atalhos de teste.
- Morte por enquanto só trava o movimento e mostra um aviso; o renascimento de verdade é o Sistema 8.

### Montar a cena de teste

Menu **Zombie Survival > Montar cena de teste de necessidades** (cria `Teste_Necessidades`). Atalhos de teste
(só funcionam com `allowDebugCommands` ligado em `VitalsSettings`):

| Tecla | Efeito |
|---|---|
| F1 | levar 10 de dano |
| F2 / F3 | comer / beber (+25) |
| F4 | fome e sede 20x mais rápidas (liga/desliga) |
| F5 | encher tudo / reviver |

Áreas no chão: vermelha = fogo (dano), azul = lago (bebe), marrom = comida, verde = cura.

## Sistemas 3 a 8 (protótipo)

Todos seguem as mesmas regras: lógica em C# puro e testável (`InventoryModel`, `CarryLogic`, `LootLogic`,
`ZombieBrain`, `NoiseSystem`, `SaveSystem`), o jogador só **pede** e o servidor **decide**, e os números ficam em
ScriptableObjects (`Data/Items`, `Data/Loot`, `Data/Zombies`, `Data/InventorySettings.asset`).

| Sistema | O que faz | Onde |
|---|---|---|
| 3 Inventário | Grade estilo extração (itens de vários tamanhos, girar com R), pilhas, bolsos 6x2 + mochila (4x3, 5x5 ou 7x6). Peso: acima de 25 kg fica **pesado** (mais lento, cansa mais), acima de 40 kg **sobrecarregado** (não corre nem pula), limite de 50 kg. Clique direito come/bebe/cura (liga com o Sistema 2), segura arma ou veste mochila. | `Items/`, `UI/InventoryView.cs` |
| 4 Loot | Tecla **E** pega o item na mira. Pontos de loot sorteiam itens da tabela da área (cidade, hospital, militar) e reaparecem um tempo depois de pegos. Soltar item fora da janela do inventário larga no chão. | `Interaction/`, `Loot/` |
| 5 Zumbis | Estados: vagando, investigando, perseguindo, atacando. Visão com ângulo e paredes (agachado é visto de mais perto). 3 tipos: comum, corredor e chefe (brutamonte). NavMesh gerado ao abrir a cena. | `Zombies/` |
| 6 Corpo a corpo | Clique esquerdo golpeia com a arma na mão (taco, faca, machado) ou soco. O servidor confere o acerto e o tempo entre golpes. | `Combat/` |
| 7 Barulho | Passos fazem barulho (agachado ≈ nada, andando pouco, correndo muito, pular/cair, golpes). Zumbis dentro do raio vão investigar. Círculos amarelos no chão mostram o barulho nas cenas de teste. | `Noise/` |
| 8 Morte e save | Ao morrer, tudo cai numa sacola no chão; **R** renasce num ponto de nascimento. Salva sozinho a cada 30 s, ao renascer e ao fechar (JSON em `Application.persistentDataPath/saves`). Mostra o tempo vivo (base para o XP no futuro). | `Persistence/` |

## Sistema 13: armas de fogo

Clique atira, botão direito mira, **R** recarrega, **B** troca entre automático e semi. Os números (pente, cadência, dano,
recuo, espalhamento, barulho) ficam na ficha do item, em `Data/Items/rifle.asset` > `Firearm`.

- `FirearmLogic` é C# puro: dano por distância, cadência, recuo e espalhamento. `PlayerFirearm` liga à rede: o dono pede
  cada tiro, o servidor confere pente e cadência, traça a bala e aplica o dano.
- As balas do pente ficam no próprio item (`ItemInstance.Loaded`) e são salvas. Ao largar a arma ou morrer, elas caem junto;
  ao guardar num armário, voltam para o inventário.
- O tiro faz barulho de 60 m. Na cabeça o dano é triplo.
- Sons provisórios, gerados por código (`ShotEffects`).
- Cena `Teste_Tiro`: alvos a 10, 25, 50 e 75 m à direita do nascimento.

## Sistema 14: crafting na mão

Fica dentro do Tab: o ícone do martelo (ou a tecla **O**) abre a tela de fabricar. Sair dela cancela, e os materiais só são gastos no fim.

- Cada receita é um arquivo em `Data/Recipes` (materiais, ferramenta, tempo, resultado), listado em `Data/RecipeBook.asset`.
- Ferramenta é exigida, mas não é gasta. Roupa vestida e arma na mão nunca viram material.
- `CraftingLogic` é C# puro: se faltar algo, nada muda. Sem espaço ou peso, a receita é feita e a sobra cai no chão.
  `PlayerCrafting` liga à rede: o dono pede, o servidor conta o tempo e confere de novo no fim.
- Álcool e produto de limpeza limpam uma pilha de bandagens sujas: pela receita, arrastando em cima ou com clique direito.
- Cena `Teste_Crafting`.

## Sistema 15: níveis, atributos e habilidades

O XP vem do tempo vivo, de matar zumbis (quem dá o último golpe) e de fabricar. Cada nível dá 1 ponto, gasto na tela da estrela no Tab.

- **Atributos:** Vitalidade (vida), Fôlego (stamina), Força (peso). **Habilidades:** Mira (recuo e espalhamento), Artesanato (tempo de fabricar).
- **Morrer tira 60% do nível.** Se os pontos gastos não couberem mais, voltam todos para redistribuir.
- Números em `Data/ProgressionSettings.asset`; o XP de cada zumbi fica na ficha dele (`xpReward`).
- `ProgressionLogic` é C# puro; `PlayerProgression` liga à rede e é onde os outros sistemas perguntam os bônus. Atalho de teste: **M** dá 100 de XP.
- Cena `Teste_Niveis`.

## Sistema 16: durabilidade e conserto de armas

Cada golpe que acerta (ou tiro) gasta a arma. Ela funciona como nova até a metade; abaixo disso bate mais fraco, erra mais e pode travar (**R** destrava). Em zero, para de funcionar.

- `durability` na ficha do item é quantos usos ela aguenta. Armas achadas já vêm usadas; as fabricadas, novas.
- **Kit de arma** (achado ou fabricado) devolve metade do estado: clique direito conserta a da mão, arrastar em cima conserta aquela.
- O item guarda o desgaste (`ItemInstance.Wear`, 0 = nova), que vai junto para o chão, armários, sacola e save.
- As contas ficam em `DurabilityLogic`. Atalho de teste: **7** gasta 30% da arma na mão.
- Cena `Teste_Durabilidade`.

## Sistema 17: coleta de madeira, pedra e metal

Bater com a ferramenta certa dá material direto no inventário: machado em árvores, picareta em rochas e carcaças de carro. Faz barulho (16 m) e gasta a ferramenta.

- Quando acaba, a árvore cai e fica o toco; depois de um tempo (10 a 15 min) volta. Quem dá o último golpe ganha XP.
- `harvestWood`, `harvestStone` e `harvestMetal` na ficha do item dizem quantas unidades saem por golpe.
- Sem ferramenta: galhos e pedras soltos no chão bastam para fazer o machado e a picareta de pedra (na mão, mais fracos).
- `ResourceNode` é a árvore/rocha/carcaça (prefabs em `Prefabs`, modelos em `Art/Models/Natureza`); a cena guarda só `ResourcePoint`.
- Sem espaço ou peso, o golpe não tira nada e o material continua lá. Atalho de teste: **8** dá mochila, machado e picareta.
- Cena `Teste_Coleta`.

## Sistema 18: bancadas e plantas

Algumas receitas pedem uma bancada por perto (3,5 m) e outras só aparecem liberadas depois de aprender com uma planta achada no loot.

- `bench`, `needsBlueprint` e `repairsHeld` na receita (`Data/Recipes`). A bancada é o componente `Workbench`; E nela abre o Fabricar nas receitas dela.
- Carpintaria: taco com pregos e mochila de trilha (planta). Metal: machado e picareta. Armas: consertar a arma da mão (100%), munição 5.56 (planta) e rifle (planta). Na mão: lança e kit médico (planta).
- Planta é um item com `teaches`: clique direito aprende e gasta. O que foi aprendido vai para o save e não se perde ao morrer.
- Atalho de teste: **9** dá plantas e materiais. Cena `Teste_Bancadas`.

## Sistema 19: construção da base

Com o **martelo** na mão aparece a barra de construir: a roda do mouse troca a peça, o clique constrói e R gira. Tudo encaixa numa grade de 3 m.

- Peças: fundação, parede, vão de porta, janela, piso/teto, escada e porta. Nascem de madeira; **Melhorar** passa para pedra e depois metal; **Demolir** devolve metade do material (ou o objeto inteiro).
- Apoio: parede precisa de chão ou parede embaixo; piso avança até 2 casas sem parede; o que fica sem apoio cai.
- Objetos (baú, cama, armário da base, fogueira, bancadas): clique direito no item, escolha o lugar e clique. A cama marca onde renascer. O armário da base protege 20 m.
- Zumbis não entram em fundação, não batem através das paredes e não nascem perto da base. Ninguém danifica a base por enquanto (isso vem com o PvP).
- Código: `Runtime/Building`. `BuildingModel` são as regras puras; `Building` é a construção na rede; `PlayerBuilding` é quem constrói; `BaseWorld` salva em `<cena>_base`. Custos em `Data/BuildingSettings`.
- Atalho de teste: **0** dá martelo, madeira, baú e cama. Cena `Teste_Construcao`.

## Sistema 20: cozinha, luvas e calçados

- **Fogueira** (feita na mão com 3 madeiras e 5 pedras): E abre as receitas dela. Batata assada, feijão quente, sopa, água fervida (água suja vira limpa) e carvão ativado. Sopa e água pedem **panela**, que não se gasta.
- Comida quente mata mais fome, não intoxica e ajuda contra o frio por alguns minutos (como +6 °C de roupa).
- Habilidade nova **Cozinha**: refeições quentes rendem +10% por ponto.
- Mãos: luvas de lã (+3 °C) e de trabalho (ferramenta gasta 30% menos). Pés: botas (+4 °C) e tênis (passos 30% mais silenciosos).
- Campos novos na ficha do item: `warmMinutes`, `toolWear`, `stepNoise`.
- Atalho de teste: **Q** dá comida crua, panela, fogueira, luvas e calçados. Cena `Teste_Cozinha`.

### Cenas de teste (menu Zombie Survival)

- **Montar cena de teste de inventário** → `Teste_Inventario`
- **Montar cena de teste de loot** → `Teste_Loot`
- **Montar cena de teste de zumbis** → `Teste_Zumbis`
- **Montar cena do protótipo completo** → `Teste_Prototipo` (tudo junto)
- **Apagar todos os saves**

### Atalhos de teste (desligue em `InventorySettings.allowDebugCommands`)

| Tecla | Efeito |
|---|---|
| Tab / I | abrir/fechar inventário |
| 1 a 6 | usar o item da hotbar; no inventário, com o mouse num item, põe ele naquele espaço |
| K | kit de roupas (inclui o cinto de teste, que libera os espaços 4 a 6 da hotbar) |
| G | rifle, 90 balas e kit de arma |
| M / 7 | +100 de XP / gasta 30% da arma na mão |
| 8 | mochila, machado e picareta |
| 9 | plantas e materiais para as bancadas |
| 0 | martelo, madeira, baú e cama |
| Q | comida crua, panela, fogueira, luvas e calçados |
| O / P | tela de fabricar / mochila e materiais de fabricação |
| Y | mordida de teste |
| F6 / F7 / F8 / F9 | kit de itens / próxima mochila / 3 sucatas (6 kg) / esvaziar |
| E | pegar item na mira |
| Clique esquerdo | golpe |
| Z / X | zumbi comum / chefe na frente |
| F10 | barulho alto (35 m) |
| R | renascer (quando morto) |
| F11 / F12 | salvar agora / apagar save |

**Para polir depois:** ícones e modelos de verdade, animações, sons, gasto de stamina nos golpes,
dividir pilhas, NavMesh pré-calculado no mapa real, XP por tempo vivo, salvar o mundo (loot e sacolas).
