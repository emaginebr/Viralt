using Viralt.Domain.Utils;
using System.Security.Cryptography;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Client;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class ClientService : IClientService
{
    public const string CLIENT_NOT_FOUND = "Participante não encontrado";

    private readonly IClientRepository<Client> _repository;
    private const string ALPHANUMERIC_CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    public const int REFERRAL_TOKEN_LENGTH = 12;
    private const int REFERRAL_TOKEN_MAX_ATTEMPTS = 10;

    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public ClientService(IClientRepository<Client> repository, ICampaignRepository<Campaign> campaignRepository, IAccessService access = null)
    {
        _repository = repository;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public ClientInfo Insert(ClientInfo dto)
    {
        var model = MapToModel(dto);
        model.CreatedAt = DbClock.UtcNow();
        if (!string.IsNullOrWhiteSpace(model.Email))
            model.Email = Client.NormalizeEmail(model.Email);
        model.TotalEntries = 0;
        model.ReferralToken = GenerateReferralToken(model.CampaignId);
        var saved = _repository.Insert(model);
        return MapToDto(saved);
    }

    public ClientInfo Update(ClientInfo dto)
    {
        var model = MapToModel(dto);
        var updated = _repository.Update(model);
        return MapToDto(updated);
    }

    public ClientInfo GetById(long clientId)
    {
        var model = _repository.GetById(clientId);
        return MapToDto(model);
    }

    public ClientInfo GetByToken(string token)
    {
        var model = _repository.GetByToken(token);
        return MapToDto(model);
    }

    public ClientInfo GetByReferralToken(long campaignId, string referralToken)
    {
        if (string.IsNullOrWhiteSpace(referralToken))
            return null;
        var model = _repository.GetByReferralToken(campaignId, referralToken.Trim());
        return MapToDto(model);
    }

    public ClientInfo GetByEmail(long campaignId, string email)
    {
        var model = _repository.GetByEmail(campaignId, email);
        return MapToDto(model);
    }

    /// <summary>Full participant list (export with personal data): owner or member with write permission.</summary>
    public List<ClientInfo> ListByCampaign(long campaignId, long userId)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);
        return _repository.ListClients(campaignId).Select(MapToDto).ToList();
    }

    public ClientInfo Disqualify(long clientId, long userId)
    {
        var model = GetOwnedClient(clientId, userId);
        model.IsDisqualified = true;
        return MapToDto(_repository.Update(model));
    }

    public void Delete(long clientId, long userId)
    {
        GetOwnedClient(clientId, userId);
        _repository.Delete(clientId);
    }

    private Client GetOwnedClient(long clientId, long userId)
    {
        var model = _repository.GetById(clientId);
        // Disqualify / delete: personal-data level (feature 016).
        _access.GetCampaignOf(model?.CampaignId, userId, AccessLevel.PersonalData, () => new NotFoundException(CLIENT_NOT_FOUND));
        return model;
    }

    /// <summary>
    /// Generates the public referral code (the value that goes in <c>?ref=</c>). It is unique per
    /// campaign and unrelated to the secret <c>Token</c>.
    /// </summary>
    private string GenerateReferralToken(long campaignId)
    {
        for (var attempt = 0; attempt < REFERRAL_TOKEN_MAX_ATTEMPTS; attempt++)
        {
            var candidate = RandomNumberGenerator.GetString(ALPHANUMERIC_CHARS, REFERRAL_TOKEN_LENGTH);
            if (!_repository.ExistsReferralToken(campaignId, candidate))
                return candidate;
        }
        throw new InvalidOperationException("Não foi possível gerar um código de indicação único.");
    }

    private static ClientInfo MapToDto(Client model)
    {
        if (model == null) return null;
        return new ClientInfo
        {
            ClientId = model.ClientId,
            CampaignId = model.CampaignId,
            CreatedAt = model.CreatedAt,
            Token = model.Token,
            Name = model.Name,
            Email = model.Email,
            Phone = model.Phone,
            Birthday = model.Birthday,
            Status = model.Status,
            ReferralToken = model.ReferralToken,
            ReferredByClientId = model.ReferredByClientId,
            IpAddress = model.IpAddress,
            CountryCode = model.CountryCode,
            UserAgent = model.UserAgent,
            TotalEntries = model.TotalEntries,
            EmailVerified = model.EmailVerified,
            EmailVerifiedAt = model.EmailVerifiedAt,
            Language = model.Language,
            IsWinner = model.IsWinner,
            IsDisqualified = model.IsDisqualified
        };
    }

    private static Client MapToModel(ClientInfo dto) => new()
    {
        ClientId = dto.ClientId,
        CampaignId = dto.CampaignId,
        CreatedAt = DbClock.ToDb(dto.CreatedAt),
        Token = dto.Token,
        Name = dto.Name,
        Email = dto.Email,
        Phone = dto.Phone,
        Birthday = dto.Birthday.HasValue ? DbClock.ToDb(dto.Birthday.Value) : null,
        Status = dto.Status,
        ReferralToken = dto.ReferralToken,
        ReferredByClientId = dto.ReferredByClientId,
        IpAddress = dto.IpAddress,
        CountryCode = dto.CountryCode,
        UserAgent = dto.UserAgent,
        TotalEntries = dto.TotalEntries,
        EmailVerified = dto.EmailVerified,
        EmailVerifiedAt = dto.EmailVerifiedAt.HasValue ? DbClock.ToDb(dto.EmailVerifiedAt.Value) : null,
        Language = EmailLanguage.NormalizeOrNull(dto.Language),
        IsWinner = dto.IsWinner,
        IsDisqualified = dto.IsDisqualified
    };
}
