using Hogwarts.Middleware.Dtos;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Hogwarts.Middleware.Integration
{
    /// <summary>
    /// Cliente da API de Hogwarts (o serviço que persiste os personagens).
    ///
    /// Diferente da versão anterior: todo o I/O é assíncrono de verdade. O código
    /// antigo chamava <c>ReadAsStringAsync().Result</c> em seis lugares — o padrão
    /// sync-over-async, que trava a thread e pode causar deadlock sob carga.
    /// </summary>
    public sealed class HogwartsApiClient : IHogwartsApiClient
    {
        private readonly HttpClient _http;
        private readonly ILogger<HogwartsApiClient> _logger;

        public HogwartsApiClient(HttpClient http, ILogger<HogwartsApiClient> logger)
        {
            _http = http;
            _logger = logger;
        }

        public async Task<CharacterResultDto> GetAsync(Guid id, CancellationToken cancellationToken)
        {
            using var resposta = await _http.GetAsync(id.ToString(), cancellationToken);

            if (resposta.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            return await LerAsync<CharacterResultDto>(resposta, cancellationToken);
        }

        public async Task<IEnumerable<CharacterResultDto>> GetByHouseAsync(
            string house,
            CancellationToken cancellationToken)
        {
            using var resposta = await _http.GetAsync(
                $"GetAllCharacterHouse/house={house}",
                cancellationToken);

            if (!resposta.IsSuccessStatusCode)
            {
                return null;
            }

            return await LerAsync<List<CharacterResultDto>>(resposta, cancellationToken);
        }

        public async Task<CharacterResultDto> PostAsync(
            CharacterInsertDto character,
            CancellationToken cancellationToken)
        {
            using var resposta = await _http.PostAsJsonAsync(string.Empty, character, cancellationToken);

            if (!resposta.IsSuccessStatusCode)
            {
                await RegistrarFalhaAsync("POST", resposta, cancellationToken);
                return null;
            }

            return await LerAsync<CharacterResultDto>(resposta, cancellationToken);
        }

        public async Task<CharacterResultDto> PutAsync(
            CharacterUpdateDto character,
            CancellationToken cancellationToken)
        {
            using var resposta = await _http.PutAsJsonAsync(string.Empty, character, cancellationToken);

            if (!resposta.IsSuccessStatusCode)
            {
                await RegistrarFalhaAsync("PUT", resposta, cancellationToken);
                return null;
            }

            return await LerAsync<CharacterResultDto>(resposta, cancellationToken);
        }

        public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
        {
            using var resposta = await _http.DeleteAsync(id.ToString(), cancellationToken);

            if (resposta.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }

            if (!resposta.IsSuccessStatusCode)
            {
                await RegistrarFalhaAsync("DELETE", resposta, cancellationToken);
                return false;
            }

            var texto = await resposta.Content.ReadAsStringAsync(cancellationToken);
            return bool.TryParse(texto, out var removido) && removido;
        }

        private static async Task<T> LerAsync<T>(HttpResponseMessage resposta, CancellationToken cancellationToken)
            where T : class
        {
            var json = await resposta.Content.ReadAsStringAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<T>(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private async Task RegistrarFalhaAsync(
            string metodo,
            HttpResponseMessage resposta,
            CancellationToken cancellationToken)
        {
            var corpo = await resposta.Content.ReadAsStringAsync(cancellationToken);
            var recorte = corpo.Length > 200 ? corpo[..200] + "…" : corpo;

            _logger.LogWarning(
                "Hogwarts API devolveu {Status} no {Metodo}. Corpo: {Corpo}",
                (int)resposta.StatusCode, metodo, recorte);
        }
    }
}
