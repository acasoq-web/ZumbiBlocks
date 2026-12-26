# Como criar mods

*English version: [Modding.md](Modding.md)*

Um mod é um programa em C#. Ele usa as mesmas classes do jogo, pode mudar qualquer valor e qualquer método, e pode trazer os próprios
modelos, sons, cenas e objetos de rede. Não existe uma lista do que um mod pode fazer: tudo o que o jogo faz, um mod também faz.

- [Instalar um mod](#instalar-um-mod)
- [Mods e servidores](#mods-e-servidores)
- [Seu primeiro mod](#seu-primeiro-mod)
- [Pasta de um mod](#pasta-de-um-mod)
- [A classe de um mod](#a-classe-de-um-mod)
- [Itens, sons, textos e regras](#itens-sons-textos-e-regras)
- [Mudar o código do jogo](#mudar-o-código-do-jogo)
- [Eventos e componentes próprios](#eventos-e-componentes-próprios)
- [Zumbis e chefes](#zumbis-e-chefes)
- [Rede](#rede)
- [Arquivos feitos na Unity](#arquivos-feitos-na-unity)
- [Página de opções](#página-de-opções)
- [Mapas](#mapas)
- [Modelos no Blender](#modelos-no-blender)
- [Encontrar erros](#encontrar-erros)
- [Exemplos](#exemplos)

## Instalar um mod

> **Mods são programas.** Eles podem fazer qualquer coisa no seu computador, como qualquer outro programa que você baixa. O jogo não
> verifica nada. Só instale mods de quem você confia.

1. No jogo, abra **Mods > Abrir pasta**.
2. Coloque o mod lá, como pasta ou como arquivo `.zip`. Não precisa extrair.
3. Volte para o jogo. O mod aparece na lista, ligado.

No Linux, o arquivo do jogo é `ZumbiBlocks.x86_64` em vez de `ZumbiBlocks.exe`. O resto deste guia é igual.

Uma pasta `Mods` ao lado do `ZumbiBlocks.exe` também funciona. É assim que uma versão do jogo pode vir com mods dentro.

Cada mod da lista pode ser ligado e desligado. O código de um mod desligado nunca roda. Quando algo está errado, o motivo aparece em
vermelho. Itens de um mod desligado continuam no seu inventário, marcados com `?`, e voltam junto com o mod.

Se o jogo não abrir por causa de um mod, abra de novo: ele percebe que a última abertura falhou e deixa todos os mods de fora uma vez.
Também dá para abrir com `ZumbiBlocks.exe -nomods`.

## Mods e servidores

| Tipo de mod | Quem precisa dele |
| --- | --- |
| Muda a partida: itens, dano, zumbis, ondas, código | Todos na partida |
| Marcado com `"clientSide": true`: aparência, sons, textos, interface | Só quem quiser |
| Um mapa feito com peças do jogo | Ninguém. O mapa é enviado para quem entra |
| Um mapa com peças de um mod | Todos na partida nesse mapa |

- A lista de servidores mostra quantos mods cada partida usa. O número fica verde quando você já tem todos.
- Enquanto você é visitante, os mods que o servidor não usa ficam desligados. Eles voltam quando você sai.
- Se faltar algum, o jogo mostra os nomes e as versões. Instale ou ligue os que faltam e clique em **Tentar de novo**.
- As cópias precisam ser iguais. Se alguém mudou um arquivo do mod, o jogo o trata como outra versão.

O jogo nunca baixa mods e nunca liga um que você deixou desligado. Quem decide o que roda no seu computador é sempre você.

## Seu primeiro mod

### Com o projeto da Unity

É o jeito mais fácil. O editor de código completa os nomes do jogo enquanto você digita e mostra os erros na hora.

1. Abra **ZumbiBlocks > Mod Kit**, escolha um nome e clique em **Create in Assets/Mods**.
2. Abra o arquivo `.cs` na pasta `Source` do novo mod, mude o preço ou o dano da arma e salve.
3. Aperte **Play**. Os mods da pasta `Assets/Mods` funcionam no editor sem mais nenhum passo.
4. Clique em **Build and install** para testar no jogo pronto, ou em **Build a .zip to share** para passar para outras pessoas.

**Copy to the project**, na mesma janela, traz um dos exemplos pronto para ser mudado.

Os mods que estão no projeto nunca entram no jogo quando você gera a build.

### Sem a Unity

Você precisa do jogo e do [.NET SDK](https://dotnet.microsoft.com/download), que é gratuito.

1. No jogo, abra **Mods > Criar mod**, escolha um nome e clique em **Criar e abrir**.
2. Mude o arquivo `.cs` da pasta `Source` com qualquer editor.
3. Rode `dotnet build` nessa pasta. O projeto usa as bibliotecas do jogo que o criou e coloca o arquivo pronto na pasta do mod.
4. Volte para a página de mods. O jogo percebe o arquivo novo e o carrega.

Objetos de rede próprios (`NetworkBehaviour`) e arquivos feitos na Unity precisam do projeto da Unity. O resto funciona dos dois jeitos.

## Pasta de um mod

```
meu-mod/
  mod.json          descrição, obrigatório
  MeuMod.dll        o código compilado
  preview.png       imagem quadrada para a lista de mods
  maps/             mapas, um .json para cada
  Source/           o código. O jogo não precisa dele
```

O resto, como imagens, sons e modelos, pode ficar em qualquer lugar da pasta. O código encontra cada arquivo pelo caminho.

```json
{
  "id": "meu-mod",
  "name": "Meu Mod",
  "version": "1.0",
  "author": "Seu nome",
  "description": "O que ele faz.",
  "requires": ["outro-mod"],
  "clientSide": false
}
```

- `id` é o nome do mod para sempre: não mude depois de publicar. Só letras minúsculas, números, `-` e `_`.
- `requires` lista os mods que carregam antes deste. O seu código pode usar as classes deles. Pode ficar de fora.
- `clientSide` diz que os outros não precisam do mod. Só use quando a partida é igual sem ele.

## A classe de um mod

O jogo cria todas as classes que derivam de `Mod`:

```csharp
using UnityEngine;
using ZumbiBlocks.Mods;

public class LifeOfAMod : Mod
{
    /// O mod foi ligado, ou o jogo abriu com ele.
    public override void OnLoad() => Debug.Log($"{Manifest.Name} está na pasta {Files.Folder}");

    /// Itens, sons, textos e regras são montados. Roda de novo sempre que a lista de mods ativos muda.
    public override void OnContent(ModContent content) { }

    /// O mod foi desligado. Pare aqui o que começou em OnLoad.
    public override void OnUnload() { }
}
```

`Files` dá acesso à pasta do mod: `Files.Picture`, `Files.LoadSound`, `Files.Model`, `Files.Text`, `Files.Bytes`, `Files.PathOf` e
`Files.Asset`. O que eles carregam é liberado sozinho quando o mod é desligado.

## Itens, sons, textos e regras

`OnContent` recebe uma cópia de tudo de que o jogo é feito. Mude como quiser: o original volta quando o mod é desligado.

```csharp
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Mods;

public class ManyChanges : Mod
{
    public override void OnContent(ModContent content)
    {
        // Uma arma nova que começa como cópia de outra. A chave dela é "meu-mod.Cannon".
        var cannon = content.AddItem<FirearmDefinition>("Cannon", "M16");
        cannon.DisplayName = "Canhão";
        cannon.Damage = 300;
        cannon.ShotsPerSecond = 1;
        content.SetSupplyWeight(cannon, 20);

        // Um item do jogo.
        content.Item<MeleeDefinition>("Machete").Range = 4;
        content.SetForSale(content.Item("Glock"), false);

        // Regras da partida, do jogador e do zumbi comum.
        content.Game.Match.zombiesPerWave = 10;
        content.Game.Player.walkSpeed = 6;
        content.Game.Zombie.health = 40;

        content.Sound(SoundNames.Footstep).Volume = .2f;
        content.SetText("pt", "menu.start", "Lutar");
    }
}
```

| Método | O que faz |
| --- | --- |
| `Item`, `AddItem`, `SetForSale`, `SetMapWeight`, `SetSupplyWeight` | Encontra e adiciona itens, e decide onde eles aparecem |
| `SetModel`, `SetSkin`, `RedrawIcon` | Aparência de um item. O ícone é desenhado a partir do modelo |
| `Sound`, `AddSound`, `SetClips` | Sons de `.wav`, `.ogg` ou `.mp3`. Com vários arquivos, um é sorteado a cada vez |
| `AddEffect`, `AddClip` | Partículas e animações dos personagens, que o código toca pelo nome |
| `ReplaceTexture` | Mostra outra imagem no lugar de uma do jogo |
| `SetText`, `LoadTexts` | Muda textos. Um código de idioma novo adiciona um idioma |
| `AddZombie` | Um novo tipo de zumbi |
| `AddPiece` | Um modelo para o editor de mapas |
| `Game` | Todo o resto: todos os valores do jogo |

Os nomes de itens, sons, efeitos, texturas e animações estão no arquivo `Names.md` do conteúdo exportado (veja
[Modelos no Blender](#modelos-no-blender)). Quando um nome não existe, a mensagem na lista de mods mostra o mais parecido.

## Mudar o código do jogo

Com a [Harmony](https://harmony.pardeike.net/articles/intro.html), que já vem no jogo, um mod roda o próprio código antes, depois ou no
lugar de qualquer método, até dos privados. O jogo aplica todas as classes com o atributo `HarmonyPatch` quando o mod é ligado e as
remove quando ele é desligado.

```csharp
using HarmonyLib;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

/// Roda antes do método. Os parâmetros têm o mesmo nome que no jogo, e "ref" deixa mudar o valor.
[HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.TakeDamage))]
static class ToughPlayers
{
    static void Prefix(ref float amount) => amount /= 2;
}

/// Roda depois do método e muda o resultado.
[HarmonyPatch(typeof(ZombieTuning), nameof(ZombieTuning.HealthAt))]
static class MoreHealth
{
    static void Postfix(ref float __result) => __result *= 1.5f;
}
```

- Um `Prefix` que devolve `false` impede o método do jogo de rodar. O mod `endless-hunt` faz isso.
- `__instance` é o objeto, e `___nome`, com três sublinhados, é um campo privado dele.
- Métodos muito pequenos, de uma ou duas linhas simples, podem ser embutidos no código que os chama. Uma mudança neles pode não ter
  efeito. Mude o método que os chama.

O código do jogo é aberto: leia para achar o método de que precisa. Sem o projeto, ferramentas como o ILSpy mostram o código dos
arquivos `ZumbiBlocks.*.dll` em `ZumbiBlocks_Data/Managed`.

## Eventos e componentes próprios

```csharp
using UnityEngine;
using UnityEngine.InputSystem;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

public class HighJump : Mod
{
    public override void OnLoad()
    {
        AddComponent<Booster>();
        GameEvents.ZombieKilled += OnKill;
    }

    public override void OnUnload() => GameEvents.ZombieKilled -= OnKill;

    void OnKill(ZombieAgent zombie, PlayerAvatar killer) => Debug.Log($"{zombie.name} morreu");
}

/// Fica em todas as cenas até o mod ser desligado.
public class Booster : MonoBehaviour
{
    void Update()
    {
        var player = PlayerAvatar.Local;
        if (player != null && player.IsAlive && Keyboard.current.jKey.wasPressedThisFrame) player.Motor.Teleport(player.transform.position + Vector3.up * 5);
    }
}
```

`GameEvents` tem `MatchLoaded`, `MatchStarted`, `WaveStarted`, `MatchLeft`, `ZombieSpawned`, `ZombieKilled`, `PlayerSpawned` e
`PlayerLifeChanged`. `HudController.Created` entrega uma camada da tela para a sua própria interface.

## Zumbis e chefes

Um tipo de zumbi tem a própria força, tamanho, cores e habilidades. Uma habilidade é um componente com o código que o torna especial:

```csharp
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

public class Leapers : Mod
{
    public override void OnContent(ModContent content)
    {
        var leaper = content.AddZombie("Leaper");
        leaper.share = .2f;     // Um em cada cinco zumbis,
        leaper.firstWave = 3;   // a partir da terceira onda.
        leaper.size = .8f;
        leaper.tuning.health = 60;
        leaper.tuning.speed = 6;
        leaper.abilities.Add(typeof(PoisonDeath));
    }
}

public class PoisonDeath : ZombieAbility
{
    public override void OnDeath()
    {
        foreach (var player in PlayerAvatar.All)
            if (Vector3.Distance(player.transform.position, transform.position) < 4) player.TakeDamage(15, false);
        Tell(1);
    }

    /// Roda em todos os computadores depois de Tell.
    public override void OnMessage(byte message, Vector3 value) => EffectPlayer.Play(EffectNames.GroundBurst, transform.position, Quaternion.LookRotation(Vector3.up));
}
```

- Com `share` em 0, o tipo só aparece quando o código chama `ZombieDirector.Instance.Spawn(wave, kind, point)`.
- `Zombie.TakeControl()` para o comportamento comum, e a habilidade passa a mover o zumbi com `Step` e `TurnTowards` e a mostrar
  animações com `Show`. `GiveBackControl()` encerra.

O mod `brute` é um chefe completo: três ataques, barra de vida, rugido, recompensa e página de opções.

## Rede

O servidor decide vida, dano, zumbis, itens e ondas. Cada jogador move o próprio personagem. Por isso, confira
`NetworkManager.Singleton.IsServer` antes de criar ou ferir algo.

- `ZombieAbility.Tell` manda uma mensagem pequena sobre um zumbi para todos os computadores.
- Para mais do que isso, faça um prefab com o seu próprio `NetworkBehaviour`, com `NetworkVariable` e `Rpc`, como em qualquer jogo com
  Netcode for GameObjects. Chame `SpawnablePrefabs.Add(prefab)` em `OnLoad` e crie cópias dele no servidor. Isso precisa do projeto da
  Unity, que completa o código das classes de rede ao compilar.
- Um mod com objetos de rede não pode ser `clientSide`.

## Arquivos feitos na Unity

Coloque prefabs, materiais, shaders, animações, partículas ou cenas em uma pasta chamada `Bundle` dentro do seu mod em `Assets/Mods`. O
Mod Kit empacota tudo, e o código pega com `Files.Asset<GameObject>("Nome")`. Componentes do seu mod nesses prefabs funcionam.
Um `Bundle` empacotado só funciona no sistema escolhido em **File > Build Profiles**, Windows ou Linux.

Para modelos, imagens e sons isso não é necessário: arquivos comuns bastam.

## Página de opções

```csharp
using UnityEngine.UIElements;
using ZumbiBlocks.Mods;
using ZumbiBlocks.UI;

public class WithOptions : Mod
{
    [System.Serializable]
    public class Options
    {
        public int lives = 3;
    }

    Options options;

    public override void OnLoad() => options = LoadOptions<Options>();

    /// O botão "Opções" aparece ao lado do mod na lista.
    public override void OnOptions(VisualElement page) => page.Add(UiKit.Picker(() => $"{options.lives} vidas", step =>
    {
        options.lives = UnityEngine.Mathf.Clamp(options.lives + step, 1, 9);
        SaveOptions(options);
    }));
}
```

A página é um elemento comum do UI Toolkit, então dá para colocar qualquer coisa nela.

## Mapas

Mapas não precisam de código. O jogo tem um editor: **Mods > Editor de mapas > Novo mapa**. **Editar cópia** começa da cidade ou de
qualquer outro mapa.

1. Escolha algo no painel da esquerda e clique onde quer colocar. Blocos e áreas também podem ser desenhados arrastando.
2. Clique em um objeto para selecionar. Arraste para mover, ou puxe as setas, os anéis (**2**) e os cubos (**3**).
3. Coloque pelo menos uma área para os **jogadores** e uma para os **zumbis**. Áreas de itens e de suprimentos enchem o mapa.
4. Aperte **F5** para testar o mapa em uma partida. Sair da partida traz você de volta para o editor.
5. **Ctrl+S** salva.

**F1** lista as teclas. Três botões no topo ajudam a achar erros: por onde os zumbis andam, como fica de noite e a verificação do mapa.

Quando você joga um mapa com outras pessoas, o jogo envia o mapa sozinho. Ninguém precisa instalar nada. Para passar um mapa para
alguém, mande o arquivo da pasta `Maps`, que fica ao lado da pasta `Mods`. Um mod também pode trazer mapas na própria pasta `maps`.

Um mapa é um arquivo de texto com um objeto em cada linha, então também dá para mudar à mão:

```json
{
  "format": 1,
  "name": "Meu mapa",
  "description": "Aparece quando o mapa é escolhido.",
  "hour": 18.5,
  "hourStays": true,
  "objects": [
    { "block": "Box", "at": [0, -0.5, 0], "size": [60, 1, 60], "color": "#4a5e2e" },
    { "piece": "House_Garage", "at": [10, -0.15, 5], "turn": 90, "paint": 2 },
    { "light": "#ffd696", "at": [4, 3, 0], "range": 10, "strength": 1.5, "nightOnly": true },
    { "light": "#ffffff", "at": [8, 6, 0], "turn": [60, 90, 0], "cone": 45, "softness": 0.4, "range": 20, "strength": 3, "effect": "Flicker" },
    { "area": "Players", "at": [0, 0, 0], "size": [6, 1, 6] },
    { "area": "Zombies", "at": [-20, 0, 20], "size": [8, 1, 8] }
  ]
}
```

| Objeto | Tipos | Outros valores |
| --- | --- | --- |
| `piece` | Um modelo do jogo ou de um mod, como `container-port.Barrel` | `turn`, `size` (1 é o original), `paint` de 0 a 5 |
| `block` | `Box`, `Ramp`, `Stairs`, `Cylinder` | `turn`, `size` em metros, `color`, `surface`: `Default`, `Metal` ou `Wood` |
| `light` | A cor dela | `range` em metros, `strength`, `nightOnly`, `effect`: `Steady`, `Flicker` ou `Pulse`. Com `cone`, a abertura em graus, ela só ilumina na direção de `turn`. `softness` de 0 a 1 suaviza a borda |
| `area` | `Players`, `Zombies`, `Items`, `Supplies`, `Ladder` | `turn`, `size` em metros |

- `at` é lado, altura e frente, em metros. O centro de um bloco fica no meio dele, e o de uma peça, no pé.
- `turn` é em graus. Uma lista de três números gira em todos os eixos.
- `hour` vai de 0 a 24. Sem ele, a partida começa na mesma hora que na cidade.
- Um mapa vai até 300 m para cada lado do centro e tem até 5000 objetos. A cidade tem menos de 400.

## Modelos no Blender

**ZumbiBlocks > Mod Kit > Export the content of the game** grava todos os modelos, ícones, imagens, sons, textos e nomes do jogo em uma
pasta. Ela serve para ser entregue a quem cria mods sem ter o projeto.

1. Abra um modelo do jogo com **Arquivo > Importar > glTF 2.0** para ver o tamanho e a posição certos.
2. Faça o seu no mesmo lugar. A origem da cena é a mão que segura o objeto.
3. Exporte com **Arquivo > Exportar > glTF 2.0**, formato **glTF Binary (.glb)**, sem compressão.
4. Carregue com `Files.Model("katana.glb")`.

- Armas de fogo apontam para **+X**. Armas brancas apontam para cima, com o fio para **+X**.
- Cores simples e imagens dos materiais funcionam. Para animações e esqueletos, use [arquivos feitos na Unity](#arquivos-feitos-na-unity).
- Um material com o nome de um do jogo, como `M_Palette`, usa o do jogo. Dê outro nome para os seus.

Em armas de fogo, estes objetos vazios (**Adicionar > Vazio**) dizem onde fica cada coisa. O nome deles precisa terminar assim:

| Fim do nome | Lugar |
| --- | --- |
| `_Muzzle` | Ponta do cano |
| `_SightAnchor` | Mira de trás, perto do olho |
| `_SightFront` | Mira da frente, na ponta |
| `_ShellEject` | Por onde saem as cápsulas |
| `_Magazine` | O carregador. Este é um objeto com malha e sai da arma durante a recarga |

Com os dois pontos da mira, o jogo alinha a arma com o olho sozinho.

As armas do jogo tiram as cores de uma imagem só, `T_Palette.png`. Copie, pinte os quadrados e use com `SetSkin`. O exemplo `golden-ak47`
faz isso com uma AK47.

## Encontrar erros

- A lista de mods mostra o motivo quando um mod não conseguiu começar.
- Tudo o que `Debug.Log` escreve, e todos os erros, ficam no arquivo `Player.log`, ao lado da pasta `Mods`.
- O jogo lê a pasta de novo cada vez que você volta para ele. Um `.dll` novo substitui o código antigo sem fechar o jogo.
- `ZumbiBlocks.exe -mods "C:\minha pasta"` usa outra pasta de mods. `-nomods` abre sem nenhum.
- Os mods não mudam durante uma partida.
- Para testar com dois jogadores em um computador, abra uma segunda cópia com `ZumbiBlocks.exe -profile second.json`.

## Exemplos

Todos estão prontos e vêm com o código, na pasta `ModExamples`.

| Mod | Mostra |
| --- | --- |
| `brute` | Um chefe com ataques próprios, sons, barra de vida, recompensa e opções |
| `endless-hunt` | Mudanças no código: ondas que chegam aos poucos, zumbis que sempre acham os jogadores |
| `horde-night` | Regras da partida, zumbis e luz do dia |
| `katana` | Arma nova com modelo do Blender |
| `laser-pistol` | Arma nova com som e cores próprios |
| `golden-ak47` | Cores novas para uma arma. Só aparência |
| `container-port` | Peças para o editor de mapas e um mapa que as usa |
| `francais` | Idioma novo |
