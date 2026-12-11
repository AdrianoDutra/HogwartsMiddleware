using Hogwarts.Middleware.Dtos;
using Hogwarts.Middleware.Integration;
using Hogwarts.Middleware.Interfaces.Service;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Hogwarts.Middleware.Services
{
    /// <summary>
    /// Regra de negócio da fachada: valida a casa na Potter API e consulta
    /// a API de Hogwarts. Não fala HTTP — depende dos dois clientes por interface.
    /// </summary>
    public sealed class CharacterService : ICharacterService
    {
        private readonly IPotterApiClient _potter;
        private readonly IHogwartsApiClient _hogwarts;
        private readonly ILogger<CharacterService> _logger;

        public CharacterService(
            IPotterApiClient potter,
            IHogwartsApiClient hogwarts,
            ILogger<CharacterService> logger)
        {
            _potter = potter;
            _hogwarts = hogwarts;
            _logger = logger;
        }

        public async Task<CasasVerificacao> VerificarCasaAsync(Guid idCasa, CancellationToken cancellationToken)
        {
            var resultado = await _potter.CasaExisteAsync(idCasa, cancellationToken);

            return resultado switch
            {
                CasasResultado.Existe => CasasVerificacao.Existe,
                CasasResultado.NaoExiste => CasasVerificacao.NaoExiste,
                _ => CasasVerificacao.Indisponivel
            };
        }

        public Task<CharacterResultDto> Get(Guid id, CancellationToken cancellationToken) =>
            _hogwarts.GetAsync(id, cancellationToken);

        public async Task<IEnumerable<CharacterResultDto>> GetAllCharacterHouse(
            string house,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(house))
            {
                return null;
            }

            return await _hogwarts.GetByHouseAsync(house, cancellationToken);
        }

        public Task<CharacterResultDto> Post(CharacterInsertDto character, CancellationToken cancellationToken) =>
            _hogwarts.PostAsync(character, cancellationToken);

        public Task<CharacterResultDto> Put(CharacterUpdateDto character, CancellationToken cancellationToken) =>
            _hogwarts.PutAsync(character, cancellationToken);

        public Task<bool> Delete(Guid id, CancellationToken cancellationToken) =>
            _hogwarts.DeleteAsync(id, cancellationToken);
    }
}
