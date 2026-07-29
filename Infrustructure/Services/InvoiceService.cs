using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Application.Interface;
using Dapper;
using Domain;
using Shared.DTO;
using Microsoft.Data.SqlClient;

namespace Infrastructure.Services;

public sealed class InvoiceService : IInvoiceService
{
    private readonly DapperContext _context;
    public InvoiceService(DapperContext context) => _context = context;

    public async Task<IReadOnlyList<InvoiceFieldDefinitionDTO>> GetFieldsAsync(int companyId, CancellationToken cancellationToken = default)
    {
        using var connection = _context.CreateConnection();
        var result = await connection.QueryAsync<InvoiceFieldDefinitionDTO>(new CommandDefinition(
            "dbo.usp_InvoiceFields_GetByCompany",
            new { CompanyId = companyId },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
        return result.ToList();
    }

    public async Task<IReadOnlyList<InvoiceFieldDefinitionDTO>> SaveFieldsAsync(int companyId, SaveInvoiceFieldsRequest request, CancellationToken cancellationToken = default)
    {
        request.Fields ??= new();
        var allowed = new[] { "text", "number", "date", "email", "tel", "textarea" };
        if (request.Fields.Any(f => string.IsNullOrWhiteSpace(f.Label) || f.Label.Trim().Length > 150 || !allowed.Contains(f.DataType)))
            throw new ValidationException("Each field needs a valid label and data type.");
        if (request.Fields.GroupBy(f => f.Label.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new ValidationException("Duplicate field labels are not allowed.");

        using var connection = _context.CreateConnection();
        try
        {
            await connection.ExecuteAsync(new CommandDefinition("dbo.usp_InvoiceFields_Save", new
            {
                CompanyId = companyId,
                FieldsJson = JsonSerializer.Serialize(request.Fields.Select((f, i) => new
                { f.Id, Label = f.Label.Trim(), f.DataType, f.IsRequired, SortOrder = i + 1 }))
            }, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        }
        catch (SqlException ex) when (ex.Number == 50001) { throw new ValidationException(ex.Message); }
        return await GetFieldsAsync(companyId, cancellationToken);
    }

    public async Task<IReadOnlyList<InvoiceDTO>> GetInvoicesAsync(int companyId, CancellationToken cancellationToken = default)
    {
        using var connection = _context.CreateConnection();
        using var multi = await connection.QueryMultipleAsync(new CommandDefinition("dbo.usp_Invoice_GetAll", new { CompanyId = companyId }, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        var invoices = (await multi.ReadAsync<InvoiceDTO>()).ToList();
        var values = (await multi.ReadAsync<InvoiceValueRow>()).ToList();
        foreach (var invoice in invoices)
            invoice.Values = values.Where(v => v.InvoiceId == invoice.Id).Select(v => new InvoiceFieldValueDTO { FieldId = v.FieldId, Label = v.Label, DataType = v.DataType, Value = v.Value }).ToList();
        return invoices;
    }

    public async Task<InvoiceDTO> CreateInvoiceAsync(int companyId, CreateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Address))
            throw new ValidationException("Name and address are required.");

        var activeFieldIds = (await GetFieldsAsync(companyId, cancellationToken))
            .Select(field => field.Id)
            .ToHashSet();
        var values = (request.Values ?? new List<InvoiceValueRequest>())
            .Where(value => activeFieldIds.Contains(value.FieldId))
            .GroupBy(value => value.FieldId)
            .Select(group => group.Last())
            .ToList();

        using var connection = _context.CreateConnection();
        int id;
        try
        {
            id = await connection.QuerySingleAsync<int>(new CommandDefinition("dbo.usp_Invoice_Create", new
            {
                CompanyId = companyId, Name = request.Name.Trim(), Address = request.Address.Trim(),
                ValuesJson = JsonSerializer.Serialize(values)
            }, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken));
        }
        catch (SqlException ex) when (ex.Number == 50001) { throw new ValidationException(ex.Message); }
        var invoices = await GetInvoicesAsync(companyId, cancellationToken);
        return invoices.Single(x => x.Id == id);
    }

    private sealed class InvoiceValueRow
    {
        public int InvoiceId { get; set; }
        public int FieldId { get; set; }
        public string Label { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public string? Value { get; set; }
    }
}
