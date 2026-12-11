using Hogwarts.Middleware.Dtos;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Hogwarts.Middleware.Interfaces.Service
{
    /// <summary>
    /// Como terminou a verificação de casa, no vocabulário da camada de serviço.
    /// </summary>
    public enum CasasVerificacao
    {
        /// <summary>A casa existe na Potter API.</summary>
        Existe,

        /// <summary>A Potter API respondeu e a casa não existe.</summary>
        NaoExiste,

        /// <summary>Não foi possível verificar (Potter API fora do ar).</summary>
        Indisponivel
    }

    public interface ICharacterService
    {
        Task<CharacterResultDto> Get(Guid id, CancellationToken cancellationToken);

        Task<IEnumerable<CharacterResultDto>> GetAllCharacterHouse(string house, CancellationToken cancellationToken);

        Task<CharacterResultDto> Post(CharacterInsertDto character, CancellationToken cancellationToken);

        Task<CharacterResultDto> Put(CharacterUpdateDto character, CancellationToken cancellationToken);

        Task<bool> Delete(Guid id, CancellationToken cancellationToken);

        Task<CasasVerificacao> VerificarCasaAsync(Guid idCasa, CancellationToken cancellationToken);
    }
}
