using Shared.DTO;

namespace Application.Interface
{
    public interface ICompany
    {
        Task<IReadOnlyList<CompanyDTO>> GetAllAsync(
            CancellationToken cancellationToken = default);

        Task<CompanyDTO?> GetCompanyByIdAsync(
            int id,
            CancellationToken cancellationToken = default);

        Task<CompanyDTO> CreateOrUpdateCompanyAsync(
            CreateOrUpdateCompanyRequest request,
            CancellationToken cancellationToken = default);

        Task<bool> DeleteCompanyAsync(
            int id,
            CancellationToken cancellationToken = default);
    }
}