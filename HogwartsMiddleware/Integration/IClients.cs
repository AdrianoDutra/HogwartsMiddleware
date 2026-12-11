using Hogwarts.Middleware.Dtos;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Hogwarts.Middleware.Integration
{
    /// <summary>
    /// Cliente da Potter API (fonte das casas).
    /// </summary>
    public interface IPotterApiClient
    {
        /// <summary>
        /// Diz se o id informado corresponde a uma casa existente na Potter API.
        /// </summary>
        Task<CasasResultado> CasaExisteAsync(Guid idCasa, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Cliente da API de Hogwarts (onde os personagens são persistidos).
    /// </summary>
    public interface IHogwartsApiClient
    {
        Task<CharacterResultDto> GetAsync(Guid id, CancellationToken cancellationToken);

        Task<IEnumerable<CharacterResultDto>> GetByHouseAsync(string house, CancellationToken cancellationToken);

        Task<CharacterResultDto> PostAsync(CharacterInsertDto character, CancellationToken cancellationToken);

        Task<CharacterResultDto> PutAsync(CharacterUpdateDto character, CancellationToken cancellationToken);

        Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Como terminou a verificação de casa.
    ///
    /// A distinção importa: antes, a Potter API fora do ar e a casa inexistente
    /// produziam a mesma resposta ao cliente (401), o que é enganoso — uma delas
    /// é problema do cliente, a outra é problema nosso.
    /// </summary>
    public enum CasasResultado
    {
        /// <summary>A casa existe na Potter API.</summary>
        Existe,

        /// <summary>A Potter API respondeu e a casa não existe.</summary>
        NaoExiste,

        /// <summary>Não foi possível verificar (serviço indisponível).</summary>
        Indisponivel
    }
}
