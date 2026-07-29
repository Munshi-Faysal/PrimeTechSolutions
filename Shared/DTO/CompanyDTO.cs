using System.ComponentModel.DataAnnotations;

namespace Shared.DTO
{
    public class CreateOrUpdateCompanyRequest
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Company name is required.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Address { get; set; }

        public List<CompanyDynamicFieldRequest> DynamicFields { get; set; } = new();
    }

    public class CompanyDynamicFieldRequest
    {
        public int FieldId { get; set; }

        [Required(ErrorMessage = "Dynamic field label is required.")]
        [MaxLength(150)]
        public string Label { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Value { get; set; }
    }

    public class CompanyDTO
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Address { get; set; }

        public List<CompanyDynamicFieldDTO> DynamicFields { get; set; } = new();
    }

    public class CompanyDynamicFieldDTO
    {
        public int FieldId { get; set; }

        public string DisplayName { get; set; } = string.Empty;

        public string DataType { get; set; } = string.Empty;

        public string? Value { get; set; }
    }
    public sealed class CompanyRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? Address { get; set; }
    }

    public sealed class CompanyDynamicFieldRow
    {
        public int CompanyId { get; set; }

        public int FieldId { get; set; }

        public string DisplayName { get; set; } = string.Empty;

        public string DataType { get; set; } = string.Empty;

        public string? Value { get; set; }
    }
}
