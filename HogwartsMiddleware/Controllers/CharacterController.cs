using Hogwarts.Middleware.Dtos;
using Hogwarts.Middleware.Interfaces.Service;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Hogwarts.Middleware.Controllers
{
    /// <summary>
    /// Fachada de personagens: valida a casa na Potter API e delega a persistência
    /// à API de Hogwarts.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Produces("application/json")]
    public class CharacterController : ControllerBase
    {
        private readonly ICharacterService _service;

        public CharacterController(ICharacterService service)
        {
            _service = service;
        }

        /// <summary>
        /// Lista os personagens de uma casa.
        /// </summary>
        /// <param name="house">Id da casa (GUID).</param>
        [HttpGet("GetAllCharacterHouse/house={house}")]
        [ProducesResponseType(typeof(object), 200)]
        [ProducesResponseType(400)]
        public async Task<IActionResult> GetAllCharacterHouse(string house, CancellationToken cancellationToken)
        {
            var lista = await _service.GetAllCharacterHouse(house, cancellationToken);

            if (lista is null)
            {
                return BadRequest(Problema(400, "Casa inválida",
                    "O id da casa não pôde ser lido ou o serviço de personagens recusou a consulta."));
            }

            return Ok(lista);
        }

        /// <summary>
        /// Busca um personagem pelo id.
        /// </summary>
        [HttpGet]
        [Route("{id}", Name = "GetWithId")]
        [ProducesResponseType(typeof(CharacterResultDto), 200)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        {
            var personagem = await _service.Get(id, cancellationToken);

            if (personagem is null)
            {
                return NotFound(Problema(404, "Personagem não encontrado", $"Nenhum personagem com o id {id}."));
            }

            return Ok(personagem);
        }

        /// <summary>
        /// Cadastra um personagem. A casa é validada na Potter API antes.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(CharacterResultDto), 201)]
        [ProducesResponseType(400)]
        [ProducesResponseType(422)]
        [ProducesResponseType(503)]
        public async Task<IActionResult> Post(
            [FromBody] CharacterInsertDto character,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // TryParse em vez de Parse: um id de casa malformado no corpo virava
            // FormatException, que escapava do catch(ArgumentException) e virava 500.
            if (!Guid.TryParse(character.house, out var idCasa))
            {
                return UnprocessableEntity(Problema(422, "Casa inválida",
                    "O campo house precisa ser o GUID de uma casa da Potter API."));
            }

            var verificacao = await _service.VerificarCasaAsync(idCasa, cancellationToken);

            switch (verificacao)
            {
                case CasasVerificacao.Indisponivel:
                    Response.Headers["Retry-After"] = "5";
                    return StatusCode(503, Problema(503, "Potter API indisponível",
                        "Não foi possível validar a casa agora. Tente de novo em instantes."));

                case CasasVerificacao.NaoExiste:
                    // Antes isto devolvia 401 (Unauthorized), que significa falta de
                    // autenticação. O problema é o conteúdo do pedido: 422.
                    return UnprocessableEntity(Problema(422, "Casa não encontrada",
                        "O id informado não corresponde a nenhuma casa da Potter API."));
            }

            var criado = await _service.Post(character, cancellationToken);

            if (criado is null)
            {
                return StatusCode(502, Problema(502, "Falha no serviço de personagens",
                    "A casa é válida, mas o serviço de personagens não aceitou o cadastro."));
            }

            return Created(new Uri(Url.Link("GetWithId", new { id = criado.id })), criado);
        }

        /// <summary>
        /// Atualiza um personagem existente.
        /// </summary>
        [HttpPut]
        [ProducesResponseType(typeof(CharacterResultDto), 200)]
        [ProducesResponseType(404)]
        [ProducesResponseType(422)]
        [ProducesResponseType(503)]
        public async Task<IActionResult> Put(
            [FromBody] CharacterUpdateDto character,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (!Guid.TryParse(character.house, out var idCasa))
            {
                return UnprocessableEntity(Problema(422, "Casa inválida",
                    "O campo house precisa ser o GUID de uma casa da Potter API."));
            }

            var verificacao = await _service.VerificarCasaAsync(idCasa, cancellationToken);

            switch (verificacao)
            {
                case CasasVerificacao.Indisponivel:
                    Response.Headers["Retry-After"] = "5";
                    return StatusCode(503, Problema(503, "Potter API indisponível",
                        "Não foi possível validar a casa agora. Tente de novo em instantes."));

                case CasasVerificacao.NaoExiste:
                    return UnprocessableEntity(Problema(422, "Casa não encontrada",
                        "O id informado não corresponde a nenhuma casa da Potter API."));
            }

            var atualizado = await _service.Put(character, cancellationToken);

            if (atualizado is null)
            {
                return NotFound(Problema(404, "Personagem não encontrado para atualizar",
                    $"Nenhum personagem com o id {character.id}."));
            }

            return Ok(atualizado);
        }

        /// <summary>
        /// Remove um personagem.
        /// </summary>
        [HttpDelete("{id}")]
        [ProducesResponseType(typeof(bool), 200)]
        [ProducesResponseType(404)]
        public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        {
            var removido = await _service.Delete(id, cancellationToken);

            if (!removido)
            {
                return NotFound(Problema(404, "Personagem não encontrado para remover",
                    $"Nenhum personagem com o id {id}."));
            }

            return Ok(true);
        }

        private static ProblemDetails Problema(int status, string titulo, string detalhe) =>
            new()
            {
                Status = status,
                Title = titulo,
                Detail = detalhe
            };
    }
}
