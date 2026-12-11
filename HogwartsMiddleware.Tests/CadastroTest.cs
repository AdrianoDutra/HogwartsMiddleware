using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using Xunit;

namespace HogwartsMiddleware.Tests;

public sealed class CadastroTest : MiddlewareTestBase
{
    [Fact(DisplayName = "POST com casa válida grava e devolve 201")]
    public async Task Post_CasaValida_Devolve_201()
    {
        PotterRespondeCasas();
        var id = Guid.NewGuid();
        HogwartsAceitaCadastro(id);

        var resposta = await Cliente.PostAsJsonAsync(
            "/api/Character",
            PersonagemValido(CasaGrifinoriaId));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);

        // A API de Hogwarts foi chamada de verdade.
        Assert.Single(Hogwarts.LogEntries);
    }

    [Fact(DisplayName = "POST com casa inexistente devolve 422, não 401")]
    public async Task Post_CasaInexistente_Devolve_422()
    {
        PotterRespondeCasas();

        var resposta = await Cliente.PostAsJsonAsync(
            "/api/Character",
            PersonagemValido(Guid.NewGuid()));

        // A versão anterior devolvia 401 (Unauthorized), que significa falta de
        // autenticação — o problema aqui é o conteúdo do pedido.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);

        // Nada foi gravado.
        Assert.Empty(Hogwarts.LogEntries);
    }

    [Fact(DisplayName = "POST com casa malformada devolve 422, não 500")]
    public async Task Post_CasaMalformada_Devolve_422()
    {
        PotterRespondeCasas();

        var resposta = await Cliente.PostAsJsonAsync(
            "/api/Character",
            PersonagemValidoComCasaString("isso-nao-e-um-guid"));

        // Antes: Guid.Parse lançava FormatException, que não é ArgumentException,
        // então escapava do catch e virava 500.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }

    [Fact(DisplayName = "POST com Potter API fora do ar devolve 503, não confunde com casa inválida")]
    public async Task Post_PotterIndisponivel_Devolve_503()
    {
        PotterForaDoAr();

        var resposta = await Cliente.PostAsJsonAsync(
            "/api/Character",
            PersonagemValido(CasaGrifinoriaId));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.True(resposta.Headers.Contains("Retry-After"));
    }

    [Fact(DisplayName = "POST sem campo obrigatório devolve 400")]
    public async Task Post_SemCampo_Devolve_400()
    {
        var resposta = await Cliente.PostAsJsonAsync(
            "/api/Character",
            new { name = "Só o nome" });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}

public sealed class ConsultaTest : MiddlewareTestBase
{
    [Fact(DisplayName = "GET de personagem inexistente devolve 404")]
    public async Task Get_Inexistente_Devolve_404()
    {
        Hogwarts
            .Given(Request.Create().UsingMethod("GET"))
            .RespondWith(Response.Create().WithStatusCode(404));

        var resposta = await Cliente.GetAsync($"/api/Character/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "GET de personagem existente devolve 200 com os dados")]
    public async Task Get_Existente_Devolve_200()
    {
        var id = Guid.NewGuid();

        Hogwarts
            .Given(Request.Create().WithPath($"/{id}").UsingMethod("GET"))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    id,
                    name = "Hermione",
                    role = "student",
                    school = "Hogwarts",
                    house = CasaGrifinoriaId.ToString(),
                    patronus = "otter"
                }));

        var resposta = await Cliente.GetAsync($"/api/Character/{id}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact(DisplayName = "DELETE de inexistente devolve 404")]
    public async Task Delete_Inexistente_Devolve_404()
    {
        Hogwarts
            .Given(Request.Create().UsingMethod("DELETE"))
            .RespondWith(Response.Create().WithStatusCode(404));

        var resposta = await Cliente.DeleteAsync($"/api/Character/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    [Fact(DisplayName = "DELETE de existente devolve 200")]
    public async Task Delete_Existente_Devolve_200()
    {
        Hogwarts
            .Given(Request.Create().UsingMethod("DELETE"))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("true"));

        var resposta = await Cliente.DeleteAsync($"/api/Character/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}
