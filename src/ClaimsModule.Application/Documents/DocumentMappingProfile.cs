using AutoMapper;
using ClaimsModule.Domain.Documents;

namespace ClaimsModule.Application.Documents;

internal sealed class DocumentMappingProfile : Profile
{
    public DocumentMappingProfile()
    {
        // The uploader's name and the link are filled after the query (DocumentLinks).
        CreateMap<ClaimDocument, DocumentDto>()
            .ForMember(d => d.UploadedByName, o => o.Ignore())
            .ForMember(d => d.DownloadUrl, o => o.Ignore())
            .ForMember(d => d.DownloadUrlExpiresAt, o => o.Ignore());
    }
}
