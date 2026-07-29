using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Application.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.DTO;

namespace API.Controllers;

[Authorize, ApiController, Route("api/invoices")]
public sealed class InvoiceController : ControllerBase
{
    private readonly IInvoiceService _invoices;
    public InvoiceController(IInvoiceService invoices) => _invoices = invoices;
    private int CompanyId => int.Parse(User.FindFirstValue("company_id")!);

    [HttpGet("fields")]
    public async Task<IActionResult> GetFields(CancellationToken ct) => Ok(new { status = 200, data = await _invoices.GetFieldsAsync(CompanyId, ct) });

    [HttpPut("fields")]
    public async Task<IActionResult> SaveFields(SaveInvoiceFieldsRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(
                new
                {
                    status = 200,
                    message = "Invoice fields saved.",
                    data = await _invoices.SaveFieldsAsync(CompanyId, request, ct)
                });
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { status = 400, message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) => Ok(new { status = 200, data = await _invoices.GetInvoicesAsync(CompanyId, ct) });

    [HttpPost]
    public async Task<IActionResult> Create(CreateInvoiceRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(
                new
                {
                    status = 200,
                    message = "Invoice created.",
                    data = await _invoices.CreateInvoiceAsync(CompanyId, request, ct)
                });
        }
        catch (ValidationException ex)
        {
            return BadRequest(new { status = 400, message = ex.Message });
        }
    }
}
