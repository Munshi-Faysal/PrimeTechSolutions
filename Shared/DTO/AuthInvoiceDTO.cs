using System.ComponentModel.DataAnnotations;

namespace Shared.DTO;

public sealed class LoginRequest
{
    [Required] public string Email { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
}

public sealed class LoginResponse
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public int CompanyId { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

public sealed class InvoiceFieldDefinitionDTO
{
    public int Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string DataType { get; set; } = "text";
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
}

public sealed class SaveInvoiceFieldsRequest
{
    public List<InvoiceFieldDefinitionDTO> Fields { get; set; } = new();
}

public sealed class InvoiceValueRequest
{
    public int FieldId { get; set; }
    public string? Value { get; set; }
}

public sealed class CreateInvoiceRequest
{
    [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
    [Required, MaxLength(500)] public string Address { get; set; } = string.Empty;
    public List<InvoiceValueRequest> Values { get; set; } = new();
}

public sealed class InvoiceDTO
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public List<InvoiceFieldValueDTO> Values { get; set; } = new();
}

public sealed class InvoiceFieldValueDTO
{
    public int FieldId { get; set; }
    public string Label { get; set; } = string.Empty;
    public string DataType { get; set; } = "text";
    public string? Value { get; set; }
}
