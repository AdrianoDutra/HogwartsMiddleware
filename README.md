# Hogwarts Middleware

Fachada sobre duas APIs externas, em **ASP.NET Core 8**: valida a casa do personagem na **Potter API** e delega a persistência à **API de Hogwarts**.

O problema de integração real: uma API de personagens acessível a quem não deveria lidar com duas dependências externas, cada uma com comportamento de falha diferente. O middleware esconde as duas atrás de um contrato só e traduz cada tipo de falha no status HTTP que o cliente precisa.

## Arquitetura

```
cliente -> CharacterController
                  |
            CharacterService        (regra: validar casa, então persistir)
               /            \
     IPotterApiClient     IHogwartsApiClient
          |                       |
     Potter API             API de Hogwarts
   (casas, com cache)      (CRUD de personagens)
```

Cada dependência tem seu próprio `HttpClient`, com seu próprio pipeline de resiliência. Os dois clientes são interfaces: o serviço nunca sabe que existe HTTP.

## Endpoints

| Método | Rota | Resposta |
|---|---|---|
| GET | `/api/Character/GetAllCharacterHouse/house={house}` | 200, ou 400 |
| GET | `/api/Character/{id}` | 200, ou 404 |
| POST | `/api/Character` | 201, 400, 422 (casa inválida/inexistente), 503 (Potter fora) |
| PUT | `/api/Character` | 200, 404, 422, 503 |
| DELETE | `/api/Character/{id}` | 200, ou 404 |
| GET | `/health` | 200 |

Contrato completo em [`docs/openapi.json`](docs/openapi.json), gerado da aplicação em execução.

## Como rodar

As duas URLs e a chave da Potter API vêm do ambiente. **Nada de segredo no repositório.**

```bash
export PotterApi__BaseUrl="http://us-central1-rh-challenges.cloudfunctions.net/potterApi/"
export PotterApi__ApiKey="..."                       # pedir ao responsável
export HogwartsApi__BaseUrl="http://localhost:5000/api/Character/"

dotnet run --project HogwartsMiddleware
```

Swagger na raiz (`http://localhost:5003`).

Sem `PotterApi__ApiKey`, a aplicação **não sobe** — e diz exatamente qual variável falta.

## Testes

```bash
dotnet test
```

**9 testes, todos passando.** A aplicação inteira sobe com `WebApplicationFactory` e **as duas dependências são servidores WireMock**: cada teste controla o que a Potter API e a API de Hogwarts respondem, e quantas chamadas receberam.

| Teste | Verifica |
|---|---|
| POST com casa válida | 201 e uma chamada à API de Hogwarts |
| POST com casa inexistente | **422** e **zero** chamadas ao destino |
| POST com casa malformada | **422** (antes: 500) |
| POST com Potter API fora do ar | **503** com `Retry-After` |
| POST sem campo obrigatório | 400 |
| GET de id inexistente | 404 |
| GET de id existente | 200 |
| DELETE de inexistente | 404 |
| DELETE de existente | 200 |

## Problemas que este repositório tinha

Cada item é um defeito real do código anterior:

**1. Chave da Potter API escrita no `appsettings.json`.** O arquivo com a chave estava commitado num repositório **público**. Agora vem de `PotterApi__ApiKey`, e a aplicação falha na subida com mensagem clara se faltar.

**2. `Guid.Parse` em casa malformada derrubava a requisição com 500.** O controller fazia `Guid.Parse(character.house)` e capturava `ArgumentException`. Mas `Guid.Parse` com texto inválido lança **`FormatException`**, que não é `ArgumentException` — a exceção escapava. Trocado por `TryParse`, com resposta 422.

**3. Casa inexistente devolvia `401 Unauthorized`.** 401 significa "você não se autenticou". O cliente estava autenticado; o que estava errado era o id da casa no corpo. Agora é `422`, que é o status correto para conteúdo inválido.

**4. Potter API fora do ar e casa inexistente davam a mesma resposta.** As duas viravam 401 — enganoso: uma é erro do cliente (não adianta repetir), a outra é infraestrutura (adianta repetir). Agora são 422 e 503, e só o 503 traz `Retry-After`.

**5. `.Result` em seis lugares.** Todo o I/O fazia `ReadAsStringAsync().Result` — o padrão *sync-over-async*, que bloqueia a thread do pool e pode causar deadlock sob carga. Trocado por `await` em todas as chamadas.

**6. Retry tratava `404` como falha transitória.** A política antiga repetia um `404` duas vezes. Um recurso que não existe não passa a existir porque você perguntou de novo — só gastava tempo e três chamadas por requisição. A resiliência atual só repete `5xx`, `408` e `429`.

**7. Uma única política de circuit breaker para dois `HttpClient`.** O mesmo objeto de política era registrado nos dois clientes. Como o Polly liga o circuito pelo estado da política, uma falha na Potter API abria o circuito da API de Hogwarts — uma dependência derrubava a outra. Agora cada cliente tem seu próprio handler.

**8. O controller duplicava o do projeto `Hogwarts`.** O arquivo `RestrationController.cs` declarava a classe `CharacterController` — nome de arquivo sem relação com o tipo. Renomeado para `CharacterController.cs`.

**9. Sem nenhum teste.** Era impossível saber se uma mudança quebrava o fluxo. Agora são 9, e os casos acima têm teste cada um.

**10. .NET 5, fora de suporte desde maio de 2022.** Migrado para .NET 8.

**11. Swagger só em Development.** Quem rodava em container nunca abria o contrato. Agora está sempre disponível.

## Decisões técnicas

**Cache de 5 minutos na lista de casas.** A lista é praticamente estática e toda criação/atualização de personagem precisa dela. Sem cache, cada POST custa uma chamada à Potter API. O cache fica no `PotterApiClient`, não no controller: é característica da fonte de dados, não regra de negócio.

**Falha de dependência tem status próprio.** O serviço devolve um enum (`Existe`, `NaoExiste`, `Indisponivel`) em vez de `bool`. Um `bool` não distinguiria "não existe" de "não consegui verificar" — e foi exatamente essa confusão que produzia o 401 enganoso.

**Resiliência no `HttpClient`, não no serviço.** Retry, timeout e circuit breaker são política de transporte. O `CharacterService` só expressa regra de negócio.

## Limitações

- **Sem autenticação.** Os endpoints são abertos: qualquer um que alcance a API pode cadastrar e apagar personagens.
- **Sem paginação** na listagem por casa.
- **O cache de casas é por processo.** Duas instâncias não compartilham nada; num deploy com réplica, cada uma consulta a Potter API na primeira vez.
- **`DELETE` devolve `200 true`**: um corpo booleano em vez de `204 No Content`, mantendo o contrato da API de baixo.

## O que fazer com a chave exposta

A chave que estava no `appsettings.json` (`6631f637-…`) **precisa ser trocada**. Removê-la do arquivo não a invalida: ela continua no histórico do Git, que é público. Só o responsável pela Potter API pode rotacioná-la.

Repositório de portfólio não é chave de produção — mas a lição vale: **segredo não entra em arquivo versionado**, nem uma vez.

## Licença

MIT — veja [LICENSE](LICENSE).
