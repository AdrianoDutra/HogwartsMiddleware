using Hogwarts.Middleware.DependencyInjection;
using Hogwarts.Middleware.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi.Models;
using System;
using System.IO;
using System.Reflection;

namespace Hogwarts
{
    public class Startup
    {
        public Startup(IConfiguration configuration, IWebHostEnvironment environment)
        {
            Configuration = configuration;
            _environment = environment;
        }

        public IConfiguration Configuration { get; }

        private readonly IWebHostEnvironment _environment;

        public void ConfigureServices(IServiceCollection services)
        {
            ConfigurationDependency.ConfigureDependencies(services);

            services.AddControllers();
            services.AddEndpointsApiExplorer();

            services.AddSwaggerGen(opcoes =>
            {
                opcoes.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "Hogwarts Middleware",
                    Version = "v1",
                    Description = "Fachada sobre a Potter API e a API de Hogwarts. " +
                                  "Valida a casa antes de gravar o personagem e isola as duas dependências externas."
                });

                var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
                if (File.Exists(xml))
                {
                    opcoes.IncludeXmlComments(xml);
                }
            });

            // ---- Potter API -------------------------------------------------
            var potterBase = LerUrlObrigatoria("PotterApi:BaseUrl", "PotterApi__BaseUrl");
            var apiKey = Configuration["PotterApi:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException(
                    "A chave da Potter API não foi configurada. " +
                    "Defina PotterApi__ApiKey no ambiente (nunca no appsettings versionado).");
            }

            services.AddHttpClient<IPotterApiClient, PotterApiClient>(cliente =>
            {
                cliente.BaseAddress = new Uri(potterBase, UriKind.Absolute);
                cliente.Timeout = TimeSpan.FromSeconds(10);
                cliente.DefaultRequestHeaders.Add("Accept", "application/json");
                cliente.DefaultRequestHeaders.Add("apikey", apiKey);
            })
            .AddStandardResilienceHandler(opcoes =>
            {
                // A lista de casas tem cache de 5 minutos; quando a Potter API está
                // fora, é melhor falhar rápido (503) do que segurar a requisição.
                opcoes.Retry.MaxRetryAttempts = 2;
                opcoes.CircuitBreaker.MinimumThroughput = 5;
                opcoes.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(20);
                opcoes.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
            });

            // ---- API de Hogwarts --------------------------------------------
            var hogwartsBase = LerUrlObrigatoria("HogwartsApi:BaseUrl", "HogwartsApi__BaseUrl");

            services.AddHttpClient<IHogwartsApiClient, HogwartsApiClient>(cliente =>
            {
                cliente.BaseAddress = new Uri(hogwartsBase, UriKind.Absolute);
                cliente.Timeout = TimeSpan.FromSeconds(10);
                cliente.DefaultRequestHeaders.Add("Accept", "application/json");
            })
            .AddStandardResilienceHandler(opcoes =>
            {
                // Um 404 aqui é "personagem não existe", não falha transitória.
                // O handler padrão só repete 5xx/408/429, que é o comportamento certo.
                opcoes.Retry.MaxRetryAttempts = 2;
                opcoes.CircuitBreaker.MinimumThroughput = 5;
                opcoes.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(20);
                opcoes.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
            });

            services.AddMemoryCache();
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            // Antes o Swagger só existia em Development, então quem subia a
            // aplicação em container via Docker nunca conseguia abrir o contrato.
            app.UseSwagger();
            app.UseSwaggerUI(opcoes =>
            {
                opcoes.SwaggerEndpoint("/swagger/v1/swagger.json", "Hogwarts Middleware v1");
                opcoes.RoutePrefix = string.Empty;
            });

            app.UseRouting();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                endpoints.MapGet("/health", () => Results.Ok(new { status = "ok" }));
            });
        }

        /// <summary>
        /// Lê uma URL obrigatória da configuração e falha com mensagem clara
        /// quando ausente, em vez de estourar ArgumentNullException no Uri.
        /// </summary>
        private string LerUrlObrigatoria(string chave, string variavelDeAmbiente)
        {
            var valor = Configuration[chave];

            if (string.IsNullOrWhiteSpace(valor))
            {
                throw new InvalidOperationException(
                    $"A configuração '{chave}' não foi definida. Defina {variavelDeAmbiente} no ambiente.");
            }

            return valor;
        }
    }
}
