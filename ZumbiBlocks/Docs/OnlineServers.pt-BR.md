# Servidores pela internet

*English version: [OnlineServers.md](OnlineServers.md)*

O jogo já vem com tudo pronto para mostrar partidas da internet na lista de servidores. Essa parte fica **desligada** até
você ligar, porque cada pessoa que compila o jogo precisa usar a própria conta da Unity.

| | Desligado (padrão) | Ligado |
| --- | --- | --- |
| Sozinho, rede local e por IP | Sim | Sim |
| Lista de servidores | Só a rede local | Rede local e internet |
| Amigos pela internet | O dono abre a porta no roteador | Sem abrir portas, pela lista ou por um código |
| Conta da Unity | Não precisa | Precisa, só de quem compila |

Quem joga não cria conta nenhuma.

## Como ligar

Abra o projeto na Unity e vá em **ZumbiBlocks > Online Servers**. A janela mostra o que já está feito e o que falta.

1. **Instale o pacote.** Clique em **Install** e espere a Unity terminar. É o pacote oficial *Multiplayer Services*.
2. **Ligue o projeto à sua conta.** Clique em **Open Services settings** (é o mesmo que **Edit > Project Settings > Services**).
   Entre na sua conta da Unity, escolha a sua organização e crie um projeto novo na nuvem.
   - Se aparecer "You are signed out", clique em **Sign in...**, que abre o login pelo Unity Hub.
   - Se já aparecer um projeto que não é seu, desvincule primeiro ou clique em **Remove the id**. Senão, as partidas vão contar para a conta de outra pessoa.
3. **Teste.** Aperte Play e abra **Começar Jogo > Entrar em servidor**. Deve aparecer "Nenhum servidor encontrado".
   Se aparecer "Os servidores da internet não estão disponíveis", veja a tabela no fim.
4. **Compile o jogo** em **File > Build Profiles**. A configuração vai junto.

Para jogar juntos, todos precisam da mesma versão compilada: as partidas de um projeto da nuvem só aparecem para jogos
compilados com esse mesmo projeto.

## Como jogar

- **Criar:** **Começar Jogo > Criar servidor**, com **Jogar pela internet** ligado.
- **Entrar pela lista:** **Entrar em servidor**. A coluna **Onde** diz se a partida é da internet ou local.
- **Entrar com código:** quem criou aperta Esc durante a partida e passa o código. O amigo usa **Entrar com código**.
- **Partida particular:** desligue **Mostrar na lista de servidores**. Ela só abre com o código.

## Quanto custa

A Unity tem uma cota grátis. Em dezembro de 2026 ela cobria, por mês, uma média de 50 jogadores conectados ao mesmo tempo e
150 GiB de dados no Relay. Acima disso a Unity cobra do dono do projeto na nuvem. Os valores mudam: confira no botão
**Limits and prices** da janela.

## Antes de distribuir

- **Distribuindo o código do projeto:** desvincule a sua conta em **Project Settings > Services**. Depois abra **Online
  Servers**: se ela avisar que os arquivos ainda têm um número (id), clique em **Remove the id**. Ele não é uma senha, mas quem
  compilar com ele usa a sua cota.
- **Distribuindo o jogo compilado:** o serviço cria uma conta anônima para cada jogador e a guarda no computador dele.
  Diga isso no aviso de privacidade do jogo.

## Problemas comuns

| O que acontece | O que fazer |
| --- | --- |
| Não existe o botão **Entrar com código** | O pacote não está instalado ou o projeto não está vinculado. Veja a janela **Online Servers**. |
| "Os servidores da internet não estão disponíveis" | Confira a internet e o Console da Unity, que mostra o motivo. Veja também no Unity Cloud se o projeto existe e se Relay e Lobby estão liberados. |
| "Não foi possível entrar neste servidor" | A partida fechou, está cheia ou o código está errado. |
| "O servidor usa outra versão do jogo" | Os dois precisam da mesma versão. |
| Uma partida que caiu continua na lista | Espere. O serviço leva cerca de um minuto para tirar a partida de um dono que sumiu. |
| Duas cópias no mesmo computador não entram na mesma partida | Abra a segunda com `ZumbiBlocks.exe -profile segundo.json`, para ela ter a própria conta. |

## Como desligar

Na mesma janela, clique em **Remove**. O jogo volta a usar só a rede local.

## Para programadores

- `IOnlineService` (`Scripts/Gameplay/Session`) é tudo o que o jogo conhece do serviço. `GameSession.Online` guarda o que está em uso.
- `UnityOnlineService` (`Scripts/Online`) é a versão da Unity. O assembly só compila quando o pacote está instalado.
- Para usar outro serviço, como Steam ou um servidor próprio, crie outra classe com essa interface e a coloque em
  `GameSession.Online` antes da primeira cena.
- Quem manda na partida continua sendo o dono: senha, versão, lotação e banimentos são verificados por ele. Pela internet, o
  banimento usa a conta anônima, então quem apaga os dados do jogo consegue voltar.
