using Shared.DTO;

namespace Application.Interface;

public interface IAuthService
{
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
}

public interface IInvoiceService
{
    Task<IReadOnlyList<InvoiceFieldDefinitionDTO>> GetFieldsAsync(int companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvoiceFieldDefinitionDTO>> SaveFieldsAsync(int companyId, SaveInvoiceFieldsRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InvoiceDTO>> GetInvoicesAsync(int companyId, CancellationToken cancellationToken = default);
    Task<InvoiceDTO> CreateInvoiceAsync(int companyId, CreateInvoiceRequest request, CancellationToken cancellationToken = default);
}
