using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Hogwarts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using Xunit;

namespace HogwartsMiddleware.Tests;

/// <summary>
/// Sobe a aplicação inteira e aponta os DOIS clientes HTTP para servidores
/// WireMock. O caminho testado é o real: HTTP entra no controller, a Potter API
/// é consultada, a API de Hogwarts é chamada — e cada dependência pode ser
/// derrubada ou responder de forma diferente.
///
/// A configuração entra por <c>ConfigureAppConfiguration</c>, não por
/// <c>UseSetting</c>: os valores têm de chegar ao <c>IConfiguration</c> que o
/// Startup lê, e essa é a forma determinística de garantir isso.
/// </summary>
public abstract class MiddlewareTestBase : IAsyncLifetime
{
    protected WireMockServer Potter { get; private set; } = default!;
    protected WireMockServer Hogwarts { get; private set; } = default!;
    protected HttpClient Cliente { get; private set; } = default!;

    private WebApplicationFactory<Startup> _fabrica = default!;

    private static readonly Guid CasaGrifinoria = Guid.Parse("1760529f-6d51-4cb1-bcb1-25087fce5bde");
    private static readonly Guid CasaCorvinal = Guid.Parse("1cd0703e-1c4c-4c9c-9c0c-11e5f2b3a2c8");

    public Task InitializeAsync()
    {
        Potter = WireMockServer.Start();
        Hogwarts = WireMockServer.Start();

        _fabrica = new WebApplicationFactory<Startup>()
            .WithWebHostBuilder(construcao =>
            {
                construcao.ConfigureAppConfiguration((_, configuracao) =>
                {
                    configuracao.AddInMemoryCollection(new Dictionary<string, string>
                    {
                        ["PotterApi:BaseUrl"] = Potter.Url + "/",
                        ["PotterApi:ApiKey"] = "chave-de-teste-nao-real",
                        ["HogwartsApi:BaseUrl"] = Hogwarts.Url + "/"
                    });
                });
            });

        Cliente = _fabrica.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Cliente.Dispose();
        _fabrica.Dispose();
        Potter.Stop();
        Potter.Dispose();
        Hogwarts.Stop();
        Hogwarts.Dispose();
        return Task.CompletedTask;
    }

    protected static Guid CasaGrifinoriaId => CasaGrifinoria;

    /// <summary>A Potter API responde com uma lista de casas contendo Grifinória.</summary>
    protected void PotterRespondeCasas()
    {
        Potter
            .Given(Request.Create().WithPath("/houses").UsingMethod("GET"))
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    houses = new object[]
                    {
                        new { id = CasaGrifinoria, name = "Gryffindor" },
                        new { id = CasaCorvinal, name = "Ravenclaw" }
                    }
                }));
    }

    protected void PotterForaDoAr()
    {
        Potter
            .Given(Request.Create().WithPath("/houses").UsingMethod("GET"))
            .RespondWith(Response.Create().WithStatusCode(500).WithBody("down"));
    }

    protected void HogwartsAceitaCadastro(Guid id)
    {
        Hogwarts
            .Given(Request.Create().WithPath("/").UsingMethod("POST"))
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithHeader("Content-Type", "application/json")
                .WithBodyAsJson(new
                {
                    id,
                    name = "Hermione",
                    role = "student",
                    school = "Hogwarts",
                    house = CasaGrifinoria.ToString(),
                    patronus = "otter"
                }));
    }

    protected static object PersonagemValido(Guid casa, string nome = "Hermione") => new
    {
        name = nome,
        role = "student",
        school = "Hogwarts",
        house = casa.ToString(),
        patronus = "otter"
    };

    protected static object PersonagemValidoComCasaString(string casa) => new
    {
        name = "Hermione",
        role = "student",
        school = "Hogwarts",
        house = casa,
        patronus = "otter"
    };
}
