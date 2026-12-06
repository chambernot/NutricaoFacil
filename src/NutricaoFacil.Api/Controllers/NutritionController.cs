using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutricaoFacil.Application.DTOs.Nutrition;
using NutricaoFacil.Application.Interfaces;

namespace NutricaoFacil.Api.Controllers;

/// <summary>
/// Endpoints REST de refeições, metas e saldo do dia (api/nutrition).
/// As rotas de análise de rótulo por imagem/OCR dessa mesma base continuam no projeto LabelWise.
/// </summary>
[ApiController]
[Route("api/nutrition")]
[AllowAnonymous] // Sem token JWT, como no LabelWise
public class NutritionController : ControllerBase
{
    private readonly INutritionService _nutritionService;

    public NutritionController(INutritionService nutritionService)
    {
        _nutritionService = nutritionService;
    }

    [HttpPost("log-meal")]
    public async Task<IActionResult> LogMeal([FromBody] ParseMealRequestDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserId))
        {
            return BadRequest(new { success = false, message = "Payload inválido. O UserId é obrigatório." });
        }

        // A validação de data/hora local garante que o registro entre no dia correto do fuso do usuário
        if (request.LocalTime == default)
        {
            request = request with { LocalTime = System.DateTime.UtcNow };
        }

        var result = await _nutritionService.ProcessMealEntryAsync(request);

        // Retorna status 200, mas sinaliza para o frontend/WhatsApp que o fluxo exige uma interação
        if (result.RequiresUserClarification)
        {
            return Ok(new
            {
                success = false,
                actionRequired = true,
                message = result.ClarificationQuestion,
                data = result
            });
        }

        return Ok(new { success = true, actionRequired = false, data = result });
    }

    [HttpGet("meals/{userId}")]
    public async Task<IActionResult> GetDailyMeals(string userId, [FromQuery] DateTime? date)
    {
        var targetDate = date ?? DateTime.UtcNow;
        var meals = await _nutritionService.GetDailyMealsAsync(userId, targetDate);
        return Ok(new { success = true, data = meals });
    }

    [HttpDelete("meals/{id}")]
    public async Task<IActionResult> DeleteMeal(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest(new { success = false, message = "O ID do registro é obrigatório." });
        }

        await _nutritionService.DeleteMealAsync(id);
        return Ok(new { success = true, message = "Registro de refeição removido com sucesso." });
    }

    [HttpPost("goals")]
    public async Task<IActionResult> SetGoal([FromBody] SetNutritionGoalDto request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.UserId))
        {
            return BadRequest(new { success = false, message = "UserId e os dados de meta são obrigatórios." });
        }

        await _nutritionService.SetUserGoalAsync(request);

        return Ok(new { success = true, message = "Meta diária salva com sucesso." });
    }

    [HttpGet("daily-status/{userId}")]
    public async Task<IActionResult> GetDailyStatus(string userId, [FromQuery] DateTime? date)
    {
        var targetDate = date ?? System.DateTime.UtcNow;
        var result = await _nutritionService.GetDailyStatusAndSuggestionAsync(userId, targetDate);
        return Ok(new { success = true, data = result });
    }
}
