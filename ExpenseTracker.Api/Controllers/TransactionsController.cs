using ExpenseTracker.Api.DTOs;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace ExpenseTracker.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _transactionService;

    // Controller 只依賴介面，完全不知道背後是 SQLite 還是 SQL Server
    public TransactionsController(ITransactionService transactionService)
    {
        _transactionService = transactionService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? month, [FromQuery] int? categoryId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var result = await _transactionService.GetTransactionsAsync(month, categoryId, page, pageSize);
        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTransactionRequest request)
    {
        var created = await _transactionService.CreateTransactionAsync(request);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTransactionRequest request)
    {
        var updated = await _transactionService.UpdateTransactionAsync(id, request);

        if (updated == null)
        {
            return NotFound($"找不到 ID 為 {id} 的消費紀錄");
        }
        
        return Ok(updated);
    }
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _transactionService.DeleteTransactionAsync(id);

        if (deleted == null)
        {
            return NotFound($"找不到 ID 為 {id} 的消費紀錄");
        }

        return Ok(deleted);
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetMonthlySummary(
    [FromQuery] int? year = null,
    [FromQuery] int? month = null)
    {
        // 若沒帶參數，預設查詢「本月」
        var now = DateTime.UtcNow;
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        var summary = await _transactionService.GetMonthlySummaryAsync(targetYear, targetMonth);
        return Ok(summary);
    }

    [HttpPut("budget")]
    public async Task<IActionResult> UpdateBudget([FromBody] UpdateBudgetRequest request)
    {
        var updatedBudget = await _transactionService.UpdateMonthlyBudgetAsync(request.MonthlyBudget);
        return Ok(new { MonthlyBudget = updatedBudget });
    }

    [HttpGet("annual-report")]
    public async Task<IActionResult> GetAnnualReport([FromQuery] int? year = null)
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var report = await _transactionService.GetAnnualReportAsync(targetYear);
        return Ok(report);
    }

}
