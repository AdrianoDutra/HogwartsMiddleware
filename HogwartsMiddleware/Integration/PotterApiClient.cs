using Hogwarts.Middleware.Dtos;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Hogwarts.Middleware.Integration
{
    /// <summary>
    /// Cliente da Potter API.
    ///
    /// A API key vem da configuração (variável de ambiente <c>PotterApi__ApiKey</c>),
    /// nunca do código ou de um appsettings commitado. Se faltar, a falha aparece
    /// na subida da aplicação, com mensagem clara, em vez de virar um 500 na
    /// primeira requisição de um usuário.
    /// </summary>
    public sealed class PotterApiClient : IPotterApiClient
    {
        private const string ChaveDoCache = "potter-api-houses";
        private static readonly TimeSpan DuracaoDoCache = TimeSpan.FromMinutes(5);

        private readonly HttpClient _http;
        private readonly IMemoryCache _cache;
        private readonly ILogger<PotterApiClient> _logger;

        public PotterApiClient(HttpClient http, IMemoryCache cache, ILogger<PotterApiClient> logger)
        {
            _http = http;
            _cache = cache;
            _logger = logger;
        }

        public async Task<CasasResultado> CasaExisteAsync(Guid idCasa, CancellationToken cancellationToken)
        {
            var casas = await ObterCasasAsync(cancellationToken);

            if (casas is null)
            {
                return CasasResultado.Indisponivel;
            }

            return casas.HousesHouses.Any(casa => casa.Id == idCasa)
                ? CasasResultado.Existe
                : CasasResultado.NaoExiste;
        }

        /// <summary>
        /// Busca as casas, com cache de 5 minutos.
        ///
        /// O cache existe porque a lista de casas é praticamente estática e toda
        /// criação de personagem precisa dela. Sem cache, cada POST e cada PUT
        /// custa uma chamada à Potter API.
        /// </summary>
        private async Task<Houses> ObterCasasAsync(CancellationToken cancellationToken)
        {
            if (_cache.TryGetValue(ChaveDoCache, out Houses emCache))
            {
                return emCache;
            }

            try
            {
                using var resposta = await _http.GetAsync("houses", cancellationToken);

                if (!resposta.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                        "Potter API devolveu {Status} ao listar as casas.",
                        (int)resposta.StatusCode);

                    return null;
                }

                var json = await resposta.Content.ReadAsStringAsync(cancellationToken);
                var casas = JsonConvert.DeserializeObject<Houses>(json);

                if (casas?.HousesHouses is null)
                {
                    _logger.LogWarning("Potter API respondeu sem a lista de casas.");
                    return null;
                }

                _cache.Set(ChaveDoCache, casas, DuracaoDoCache);
                return casas;
            }
            catch (Exception excecao) when (excecao is HttpRequestException or TaskCanceledException)
            {
                // Indisponibilidade não é erro de negócio: devolve null e quem
                // chamou decide o status (503), em vez de deixar a exceção virar 500.
                _logger.LogWarning(excecao, "Não foi possível consultar a Potter API.");
                return null;
            }
        }
    }
}
