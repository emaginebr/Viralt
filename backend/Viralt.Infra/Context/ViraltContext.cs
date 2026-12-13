using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;

namespace Viralt.Infra.Context;

public partial class ViraltContext : DbContext
{
    public ViraltContext()
    {
    }

    public ViraltContext(DbContextOptions<ViraltContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Campaign> Campaigns { get; set; }
    public virtual DbSet<CampaignEntry> CampaignEntries { get; set; }
    public virtual DbSet<CampaignEntryOption> CampaignEntryOptions { get; set; }
    public virtual DbSet<CampaignField> CampaignFields { get; set; }
    public virtual DbSet<CampaignFieldOption> CampaignFieldOptions { get; set; }
    public virtual DbSet<Client> Clients { get; set; }
    public virtual DbSet<ClientEntry> ClientEntries { get; set; }
    public virtual DbSet<Prize> Prizes { get; set; }
    public virtual DbSet<Winner> Winners { get; set; }
    public virtual DbSet<CampaignView> CampaignViews { get; set; }
    public virtual DbSet<Brand> Brands { get; set; }
    public virtual DbSet<BrandProfile> BrandProfiles { get; set; }
    public virtual DbSet<Referral> Referrals { get; set; }
    public virtual DbSet<Submission> Submissions { get; set; }
    public virtual DbSet<Vote> Votes { get; set; }
    public virtual DbSet<Webhook> Webhooks { get; set; }
    public virtual DbSet<UnlockReward> UnlockRewards { get; set; }
    public virtual DbSet<ClientReward> ClientRewards { get; set; }
    public virtual DbSet<User> Users { get; set; }
    public virtual DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
    public virtual DbSet<EmailConfirmationToken> EmailConfirmationTokens { get; set; }
    public virtual DbSet<EmailInvite> EmailInvites { get; set; }
    public virtual DbSet<PersonalAccessToken> PersonalAccessTokens { get; set; }
    public virtual DbSet<TeamMember> TeamMembers { get; set; }
    public virtual DbSet<BrandWritePermission> BrandWritePermissions { get; set; }
    public virtual DbSet<TeamInvite> TeamInvites { get; set; }
    public virtual DbSet<Subscription> Subscriptions { get; set; }
    public virtual DbSet<Order> Orders { get; set; }
    public virtual DbSet<PaymentEvent> PaymentEvents { get; set; }
    public virtual DbSet<UserSavedCard> UserSavedCards { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Campaign>(entity =>
        {
            entity.HasKey(e => e.CampaignId).HasName("campaigns_pkey");
            entity.ToTable("campaigns");

            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.BgImage).HasMaxLength(80).HasColumnName("bg_image");
            // smallint with a DB default for existing rows; ValueGeneratedNever so EF always sends
            // the value (BgOverlay.None = 0 is the CLR default and must not become the DB default).
            entity.Property(e => e.BgImageMode)
                .HasConversion<short>()
                .HasColumnType("smallint")
                .HasDefaultValue(1)
                .ValueGeneratedNever()
                .HasColumnName("bg_image_mode");
            entity.Property(e => e.BgOverlay)
                .HasConversion<short>()
                .HasColumnType("smallint")
                .HasDefaultValue(2)
                .ValueGeneratedNever()
                .HasColumnName("bg_overlay");
            entity.Property(e => e.CustomCss).HasColumnName("custom_css");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.EmailRequired).HasDefaultValue(true).HasColumnName("email_required");
            entity.Property(e => e.EndTime).HasColumnType("timestamp without time zone").HasColumnName("end_time");
            entity.Property(e => e.MinAge).HasColumnName("min_age");
            entity.Property(e => e.MinEntry).HasColumnName("min_entry");
            entity.Property(e => e.NameRequired).HasDefaultValue(true).HasColumnName("name_required");
            entity.Property(e => e.PhoneRequired).HasDefaultValue(false).HasColumnName("phone_required");
            entity.Property(e => e.StartTime).HasColumnType("timestamp without time zone").HasColumnName("start_time");
            entity.Property(e => e.Status).HasDefaultValue(1).HasColumnName("status");
            entity.Property(e => e.Title).IsRequired().HasMaxLength(260).HasColumnName("title");
            entity.Property(e => e.TopImage).HasMaxLength(80).HasColumnName("top_image");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.YoutubeUrl).HasMaxLength(300).HasColumnName("youtube_url");
            entity.Property(e => e.Slug).IsRequired().HasMaxLength(260).HasColumnName("slug");
            entity.Property(e => e.Timezone).HasMaxLength(60).HasColumnName("timezone");
            entity.Property(e => e.MaxEntriesPerUser).HasColumnName("max_entries_per_user");
            entity.Property(e => e.WinnerCount).HasColumnName("winner_count");
            entity.Property(e => e.IsPublished).HasDefaultValue(false).HasColumnName("is_published");
            entity.Property(e => e.Password).HasColumnName("password");
            entity.Property(e => e.ThemePrimaryColor).HasMaxLength(7).HasColumnName("theme_primary_color");
            entity.Property(e => e.ThemeSecondaryColor).HasMaxLength(7).HasColumnName("theme_secondary_color");
            entity.Property(e => e.ThemeBgColor).HasMaxLength(7).HasColumnName("theme_bg_color");
            entity.Property(e => e.ThemeFont).HasMaxLength(80).HasColumnName("theme_font");
            entity.Property(e => e.LogoImage).HasMaxLength(80).HasColumnName("logo_image");
            entity.Property(e => e.TermsUrl).HasMaxLength(500).HasColumnName("terms_url");
            entity.Property(e => e.RedirectUrl).HasMaxLength(500).HasColumnName("redirect_url");
            entity.Property(e => e.WelcomeEmailEnabled).HasDefaultValue(false).HasColumnName("welcome_email_enabled");
            entity.Property(e => e.WelcomeEmailSubject).HasMaxLength(260).HasColumnName("welcome_email_subject");
            entity.Property(e => e.WelcomeEmailBody).HasColumnName("welcome_email_body");
            entity.Property(e => e.GeoCountries).HasColumnName("geo_countries");
            entity.Property(e => e.BlockVpn).HasDefaultValue(false).HasColumnName("block_vpn");
            entity.Property(e => e.RequireEmailVerification).HasDefaultValue(false).HasColumnName("require_email_verification");
            entity.Property(e => e.EntryType).HasDefaultValue(1).HasColumnName("entry_type");
            entity.Property(e => e.TotalEntries).HasDefaultValue(0L).HasColumnName("total_entries");
            entity.Property(e => e.TotalParticipants).HasDefaultValue(0L).HasColumnName("total_participants");
            entity.Property(e => e.ViewCount).HasDefaultValue(0L).HasColumnName("view_count");
            entity.Property(e => e.GaTrackingId).HasMaxLength(30).HasColumnName("ga_tracking_id");
            entity.Property(e => e.FbPixelId).HasMaxLength(30).HasColumnName("fb_pixel_id");
            entity.Property(e => e.TiktokPixelId).HasMaxLength(30).HasColumnName("tiktok_pixel_id");
            entity.Property(e => e.GtmId).HasMaxLength(30).HasColumnName("gtm_id");
            entity.Property(e => e.BrandId).HasColumnName("brand_id");
            entity.Property(e => e.Language).HasMaxLength(5).HasColumnName("language");
            // Feature 016 (research R3): who created the campaign; user_id stays the brand owner.
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");

            entity.HasOne(d => d.Brand).WithMany(p => p.Campaigns)
                .HasForeignKey(d => d.BrandId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_brand_campaign");

            // No navigation property on purpose: GraphQL infers types from Campaign and must
            // never reach the User entity (password hash).
            entity.HasOne<User>().WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_campaign");

            entity.HasOne<User>().WithMany()
                .HasForeignKey(d => d.CreatedByUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_campaign_created_by");
        });

        modelBuilder.Entity<CampaignEntry>(entity =>
        {
            entity.HasKey(e => e.EntryId).HasName("campaign_entries_pkey");
            entity.ToTable("campaign_entries");

            entity.Property(e => e.EntryId).HasColumnName("entry_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.Daily).HasDefaultValue(false).HasColumnName("daily");
            entity.Property(e => e.Entries).HasDefaultValue(0).HasColumnName("entries");
            entity.Property(e => e.EntryLabel).HasMaxLength(300).HasColumnName("entry_label");
            entity.Property(e => e.EntryType).HasDefaultValue(1).HasColumnName("entry_type");
            entity.Property(e => e.EntryValue).HasMaxLength(300).HasColumnName("entry_value");
            entity.Property(e => e.Mandatory).HasDefaultValue(false).HasColumnName("mandatory");
            entity.Property(e => e.Title).IsRequired().HasMaxLength(300).HasColumnName("title");
            entity.Property(e => e.SortOrder).HasDefaultValue(0).HasColumnName("sort_order");
            entity.Property(e => e.UnlockAfterPoints).HasDefaultValue(0).HasColumnName("unlock_after_points");
            entity.Property(e => e.RequireVerification).HasDefaultValue(false).HasColumnName("require_verification");
            entity.Property(e => e.Icon).HasMaxLength(80).HasColumnName("icon");
            entity.Property(e => e.Instructions).HasMaxLength(500).HasColumnName("instructions");
            entity.Property(e => e.TargetUrl).HasMaxLength(500).HasColumnName("target_url");
            entity.Property(e => e.ExternalProvider).HasMaxLength(50).HasColumnName("external_provider");
            entity.Property(e => e.ExternalEntryId).HasMaxLength(200).HasColumnName("external_entry_id");
            entity.Property(e => e.EventStartAt).HasColumnType("timestamp without time zone").HasColumnName("event_start_at");
            entity.Property(e => e.EventEndAt).HasColumnType("timestamp without time zone").HasColumnName("event_end_at");
            entity.Property(e => e.ReferralLimit).HasColumnName("referral_limit");
            entity.Property(e => e.MinPreviousCampaigns).HasColumnName("min_previous_campaigns");
            entity.Property(e => e.SurveyData).HasColumnType("jsonb").HasColumnName("survey_data");
            entity.Property(e => e.MinMentions).HasColumnName("min_mentions");
            // Feature 014 (research R3): target resolved from the brand profile on read.
            entity.Property(e => e.UseBrandProfile).HasDefaultValue(false).HasColumnName("use_brand_profile");

            entity.HasOne(d => d.Campaign).WithMany(p => p.CampaignEntries)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_entry");
        });

        modelBuilder.Entity<CampaignEntryOption>(entity =>
        {
            entity.HasKey(e => e.OptionId).HasName("campaign_entry_options_pkey");
            entity.ToTable("campaign_entry_options");

            entity.Property(e => e.OptionId).HasColumnName("option_id");
            entity.Property(e => e.EntryId).HasColumnName("entry_id");
            entity.Property(e => e.OptionKey).IsRequired().HasMaxLength(80).HasColumnName("option_key");
            entity.Property(e => e.OptionValue).IsRequired().HasMaxLength(120).HasColumnName("option_value");

            entity.HasOne(d => d.Entry).WithMany(p => p.CampaignEntryOptions)
                .HasForeignKey(d => d.EntryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_entry_options");
        });

        modelBuilder.Entity<CampaignField>(entity =>
        {
            entity.HasKey(e => e.FieldId).HasName("campaign_fields_pkey");
            entity.ToTable("campaign_fields");

            entity.Property(e => e.FieldId).HasColumnName("field_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.FieldType).HasDefaultValue(1).HasColumnName("field_type");
            entity.Property(e => e.Required).HasDefaultValue(false).HasColumnName("required");
            entity.Property(e => e.Title).IsRequired().HasMaxLength(300).HasColumnName("title");

            entity.HasOne(d => d.Campaign).WithMany(p => p.CampaignFields)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_field");
        });

        modelBuilder.Entity<CampaignFieldOption>(entity =>
        {
            entity.HasKey(e => e.OptionId).HasName("campaign_field_options_pkey");
            entity.ToTable("campaign_field_options");

            entity.Property(e => e.OptionId).HasColumnName("option_id");
            entity.Property(e => e.FieldId).HasColumnName("field_id");
            entity.Property(e => e.OptionKey).IsRequired().HasMaxLength(80).HasColumnName("option_key");
            entity.Property(e => e.OptionValue).IsRequired().HasMaxLength(120).HasColumnName("option_value");

            entity.HasOne(d => d.Field).WithMany(p => p.CampaignFieldOptions)
                .HasForeignKey(d => d.FieldId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_field_options");
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(e => e.ClientId).HasName("clients_pkey");
            entity.ToTable("clients");

            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.Birthday).HasColumnType("timestamp without time zone").HasColumnName("birthday");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.Email).HasMaxLength(180).HasColumnName("email");
            entity.Property(e => e.Name).HasMaxLength(180).HasColumnName("name");
            entity.Property(e => e.Phone).HasMaxLength(30).HasColumnName("phone");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.Token).HasMaxLength(180).HasColumnName("token");
            entity.Property(e => e.ReferralToken).IsRequired().HasMaxLength(20).HasColumnName("referral_token");
            entity.Property(e => e.ReferredByClientId).HasColumnName("referred_by_client_id");
            entity.Property(e => e.IpAddress).HasMaxLength(45).HasColumnName("ip_address");
            entity.Property(e => e.CountryCode).HasMaxLength(2).HasColumnName("country_code");
            entity.Property(e => e.UserAgent).HasMaxLength(500).HasColumnName("user_agent");
            entity.Property(e => e.TotalEntries).HasDefaultValue(0).HasColumnName("total_entries");
            entity.Property(e => e.EmailVerified).HasDefaultValue(false).HasColumnName("email_verified");
            entity.Property(e => e.EmailVerifiedAt).HasColumnType("timestamp without time zone").HasColumnName("email_verified_at");
            entity.Property(e => e.Language).HasMaxLength(5).HasColumnName("language");
            entity.Property(e => e.IsWinner).HasDefaultValue(false).HasColumnName("is_winner");
            entity.Property(e => e.IsDisqualified).HasDefaultValue(false).HasColumnName("is_disqualified");

            entity.HasIndex(e => new { e.CampaignId, e.ReferralToken })
                .IsUnique()
                .HasDatabaseName("ix_clients_campaign_referral");

            entity.HasOne(d => d.Campaign).WithMany(p => p.Clients)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_clients");
        });

        modelBuilder.Entity<ClientEntry>(entity =>
        {
            // 1:N: one row per completion (several participants, or one per day for daily entries).
            entity.HasKey(e => e.ClientEntryId).HasName("client_entries_pkey");
            entity.ToTable("client_entries");

            entity.Property(e => e.ClientEntryId).HasColumnName("client_entry_id");
            entity.Property(e => e.EntryId).HasColumnName("entry_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.EntryValue).HasMaxLength(300).HasColumnName("entry_value");
            entity.Property(e => e.Status).HasDefaultValue(1).HasColumnName("status");
            entity.Property(e => e.CompletedAt).IsRequired().HasColumnType("timestamp without time zone").HasColumnName("completed_at");
            entity.Property(e => e.Verified).HasDefaultValue(false).HasColumnName("verified");
            entity.Property(e => e.VerificationData).HasColumnName("verification_data");
            entity.Property(e => e.EntriesEarned).HasDefaultValue(0).HasColumnName("entries_earned");
            entity.Property(e => e.FileKey).HasMaxLength(300).HasColumnName("file_key");
            entity.Property(e => e.FileContentType).HasMaxLength(100).HasColumnName("file_content_type");
            entity.Property(e => e.RejectionReason).HasMaxLength(300).HasColumnName("rejection_reason");
            entity.Property(e => e.ReviewedAt).HasColumnType("timestamp without time zone").HasColumnName("reviewed_at");
            entity.Property(e => e.AnswerData).HasColumnType("jsonb").HasColumnName("answer_data");

            entity.HasIndex(e => new { e.ClientId, e.EntryId })
                .HasDatabaseName("ix_client_entries_client_entry");

            entity.HasOne(d => d.Client).WithMany(p => p.ClientEntries)
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_entry_client");

            entity.HasOne(d => d.Entry).WithMany(p => p.ClientEntries)
                .HasForeignKey(d => d.EntryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_entry_client_entry");
        });

        modelBuilder.Entity<Prize>(entity =>
        {
            entity.HasKey(e => e.PrizeId).HasName("prizes_pkey");
            entity.ToTable("prizes");

            entity.Property(e => e.PrizeId).HasColumnName("prize_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.Title).IsRequired().HasMaxLength(260).HasColumnName("title");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Image).HasMaxLength(80).HasColumnName("image");
            entity.Property(e => e.Quantity).HasDefaultValue(1).HasColumnName("quantity");
            entity.Property(e => e.PrizeType).HasDefaultValue(1).HasColumnName("prize_type");
            entity.Property(e => e.CouponCode).HasMaxLength(100).HasColumnName("coupon_code");
            entity.Property(e => e.SortOrder).HasDefaultValue(0).HasColumnName("sort_order");
            entity.Property(e => e.MinEntriesRequired).HasColumnName("min_entries_required");

            entity.HasOne(d => d.Campaign).WithMany(p => p.Prizes)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_prize");
        });

        modelBuilder.Entity<Winner>(entity =>
        {
            entity.HasKey(e => e.WinnerId).HasName("winners_pkey");
            entity.ToTable("winners");

            entity.Property(e => e.WinnerId).HasColumnName("winner_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.PrizeId).HasColumnName("prize_id");
            entity.Property(e => e.SelectedAt).HasColumnType("timestamp without time zone").HasColumnName("selected_at");
            entity.Property(e => e.SelectionMethod).HasDefaultValue(1).HasColumnName("selection_method");
            entity.Property(e => e.Notified).HasDefaultValue(false).HasColumnName("notified");
            entity.Property(e => e.Claimed).HasDefaultValue(false).HasColumnName("claimed");
            entity.Property(e => e.ClaimData).HasColumnName("claim_data");

            entity.HasOne(d => d.Campaign).WithMany(p => p.Winners)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_winner");

            entity.HasOne(d => d.Client).WithMany()
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_winner");

            entity.HasOne(d => d.Prize).WithMany(p => p.Winners)
                .HasForeignKey(d => d.PrizeId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_prize_winner");
        });

        modelBuilder.Entity<CampaignView>(entity =>
        {
            entity.HasKey(e => e.ViewId).HasName("campaign_views_pkey");
            entity.ToTable("campaign_views");

            entity.Property(e => e.ViewId).HasColumnName("view_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.ViewedAt).HasColumnType("timestamp without time zone").HasColumnName("viewed_at");
            entity.Property(e => e.IpAddress).HasMaxLength(45).HasColumnName("ip_address");
            entity.Property(e => e.UserAgent).HasMaxLength(500).HasColumnName("user_agent");
            entity.Property(e => e.Referrer).HasMaxLength(500).HasColumnName("referrer");
            entity.Property(e => e.CountryCode).HasMaxLength(2).HasColumnName("country_code");

            entity.HasOne(d => d.Campaign).WithMany(p => p.CampaignViews)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_view");
        });

        modelBuilder.Entity<Brand>(entity =>
        {
            entity.HasKey(e => e.BrandId).HasName("brands_pkey");
            entity.ToTable("brands");

            entity.Property(e => e.BrandId).HasColumnName("brand_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Name).IsRequired().HasMaxLength(260).HasColumnName("name");
            entity.Property(e => e.Slug).IsRequired().HasMaxLength(260).HasColumnName("slug");
            entity.Property(e => e.LogoImage).HasMaxLength(80).HasColumnName("logo_image");
            entity.Property(e => e.PrimaryColor).HasMaxLength(7).HasColumnName("primary_color");
            entity.Property(e => e.CustomDomain).HasMaxLength(260).HasColumnName("custom_domain");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            // Feature 014 (data-model): website, contact e-mail and profiles.
            entity.Property(e => e.WebsiteUrl).HasMaxLength(500).HasColumnName("website_url");
            entity.Property(e => e.ContactEmail).HasMaxLength(260).HasColumnName("contact_email");
            entity.Property(e => e.ShowContactEmail).HasDefaultValue(false).HasColumnName("show_contact_email");
            entity.Property(e => e.UpdatedAt).HasColumnType("timestamp without time zone").HasColumnName("updated_at");

            entity.HasIndex(e => new { e.UserId, e.Slug }).IsUnique().HasDatabaseName("ux_brands_user_slug");

            entity.HasOne<User>().WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_brand");
        });

        // Feature 014 (data-model, research R2/R4): one profile per network, up to 10 extra links (99).
        modelBuilder.Entity<BrandProfile>(entity =>
        {
            entity.HasKey(e => e.BrandProfileId).HasName("brand_profiles_pkey");
            entity.ToTable("brand_profiles");

            entity.Property(e => e.BrandProfileId).HasColumnName("brand_profile_id");
            entity.Property(e => e.BrandId).HasColumnName("brand_id");
            entity.Property(e => e.Network).HasColumnName("network");
            entity.Property(e => e.Url).IsRequired().HasMaxLength(500).HasColumnName("url");
            entity.Property(e => e.Label).HasMaxLength(80).HasColumnName("label");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");

            // Partial unique index: extra links (99) may repeat.
            entity.HasIndex(e => new { e.BrandId, e.Network })
                .IsUnique()
                .HasFilter("network <> 99")
                .HasDatabaseName("ux_brand_profiles_brand_network");

            entity.HasOne<Brand>().WithMany(p => p.Profiles)
                .HasForeignKey(d => d.BrandId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_brand_profile");
        });

        modelBuilder.Entity<Referral>(entity =>
        {
            entity.HasKey(e => e.ReferralId).HasName("referrals_pkey");
            entity.ToTable("referrals");

            entity.Property(e => e.ReferralId).HasColumnName("referral_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.ReferrerClientId).HasColumnName("referrer_client_id");
            entity.Property(e => e.ReferredClientId).HasColumnName("referred_client_id");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.BonusEntriesAwarded).HasDefaultValue(0).HasColumnName("bonus_entries_awarded");
            entity.Property(e => e.EntryId).HasColumnName("entry_id");

            // Refer-a-friend entry that credited the referral (feature 009); no navigation.
            entity.HasOne<CampaignEntry>().WithMany()
                .HasForeignKey(d => d.EntryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_entry_referral");

            entity.HasOne(d => d.Campaign).WithMany()
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_referral");

            entity.HasOne(d => d.ReferrerClient).WithMany()
                .HasForeignKey(d => d.ReferrerClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_referrer_client");

            entity.HasOne(d => d.ReferredClient).WithMany()
                .HasForeignKey(d => d.ReferredClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_referred_client");
        });

        modelBuilder.Entity<Submission>(entity =>
        {
            entity.HasKey(e => e.SubmissionId).HasName("submissions_pkey");
            entity.ToTable("submissions");

            entity.Property(e => e.SubmissionId).HasColumnName("submission_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.FileUrl).IsRequired().HasMaxLength(200).HasColumnName("file_url");
            entity.Property(e => e.FileType).HasColumnName("file_type");
            entity.Property(e => e.Caption).HasMaxLength(500).HasColumnName("caption");
            entity.Property(e => e.Status).HasDefaultValue(0).HasColumnName("status");
            entity.Property(e => e.VoteCount).HasDefaultValue(0).HasColumnName("vote_count");
            entity.Property(e => e.JudgeScore).HasColumnName("judge_score");
            entity.Property(e => e.SubmittedAt).HasColumnType("timestamp without time zone").HasColumnName("submitted_at");

            entity.HasOne(d => d.Campaign).WithMany(p => p.Submissions)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_submission");

            entity.HasOne(d => d.Client).WithMany()
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_submission");
        });

        modelBuilder.Entity<Vote>(entity =>
        {
            entity.HasKey(e => e.VoteId).HasName("votes_pkey");
            entity.ToTable("votes");

            entity.Property(e => e.VoteId).HasColumnName("vote_id");
            entity.Property(e => e.SubmissionId).HasColumnName("submission_id");
            entity.Property(e => e.IpAddress).IsRequired().HasMaxLength(45).HasColumnName("ip_address");
            entity.Property(e => e.VotedAt).HasColumnType("timestamp without time zone").HasColumnName("voted_at");

            entity.HasOne(d => d.Submission).WithMany(p => p.Votes)
                .HasForeignKey(d => d.SubmissionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_submission_vote");
        });

        modelBuilder.Entity<Webhook>(entity =>
        {
            entity.HasKey(e => e.WebhookId).HasName("webhooks_pkey");
            entity.ToTable("webhooks");

            entity.Property(e => e.WebhookId).HasColumnName("webhook_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Url).IsRequired().HasMaxLength(500).HasColumnName("url");
            entity.Property(e => e.Secret).IsRequired().HasMaxLength(100).HasColumnName("secret");
            entity.Property(e => e.Events).HasColumnName("events");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");

            entity.HasOne<User>().WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_webhook");
        });

        modelBuilder.Entity<UnlockReward>(entity =>
        {
            entity.HasKey(e => e.RewardId).HasName("unlock_rewards_pkey");
            entity.ToTable("unlock_rewards");

            entity.Property(e => e.RewardId).HasColumnName("reward_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.Title).IsRequired().HasMaxLength(260).HasColumnName("title");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.EntriesThreshold).HasColumnName("entries_threshold");
            entity.Property(e => e.RewardType).HasDefaultValue(1).HasColumnName("reward_type");
            entity.Property(e => e.RewardValue).HasColumnName("reward_value");
            entity.Property(e => e.Image).HasMaxLength(80).HasColumnName("image");

            entity.HasOne(d => d.Campaign).WithMany(p => p.UnlockRewards)
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_reward");
        });

        modelBuilder.Entity<ClientReward>(entity =>
        {
            entity.HasKey(e => e.ClientRewardId).HasName("client_rewards_pkey");
            entity.ToTable("client_rewards");

            entity.Property(e => e.ClientRewardId).HasColumnName("client_reward_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.RewardId).HasColumnName("reward_id");
            entity.Property(e => e.UnlockedAt).HasColumnType("timestamp without time zone").HasColumnName("unlocked_at");

            entity.HasOne(d => d.Client).WithMany(p => p.ClientRewards)
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_reward");

            entity.HasOne(d => d.Reward).WithMany(p => p.ClientRewards)
                .HasForeignKey(d => d.RewardId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_reward_client_reward");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.UserId).HasName("users_pkey");
            entity.ToTable("users");

            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Name).IsRequired().HasMaxLength(120).HasColumnName("name");
            entity.Property(e => e.Email).IsRequired().HasMaxLength(180).HasColumnName("email");
            entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(512).HasColumnName("password_hash");
            entity.Property(e => e.IsActive).HasDefaultValue(true).HasColumnName("is_active");
            entity.Property(e => e.FailedLoginCount).HasDefaultValue(0).HasColumnName("failed_login_count");
            entity.Property(e => e.LockoutUntil).HasColumnType("timestamp without time zone").HasColumnName("lockout_until");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnType("timestamp without time zone").HasColumnName("updated_at");
            entity.Property(e => e.LastLoginAt).HasColumnType("timestamp without time zone").HasColumnName("last_login_at");
            entity.Property(e => e.EmailConfirmedAt).HasColumnType("timestamp without time zone").HasColumnName("email_confirmed_at");
            entity.Ignore(e => e.EmailConfirmed);
            // Feature 017 (data-model): plan of the account; existing accounts get 'free' (default).
            entity.Property(e => e.PlanKey).IsRequired().HasMaxLength(20).HasDefaultValue("free").HasColumnName("plan_key");
            entity.Property(e => e.PlanRenewsAt).HasColumnType("timestamp without time zone").HasColumnName("plan_renews_at");
            entity.Property(e => e.CpfCnpj).HasMaxLength(14).HasColumnName("cpf_cnpj");
            entity.Property(e => e.GatewayCustomerId).HasMaxLength(64).HasColumnName("gateway_customer_id");
            entity.Property(e => e.BillingName).HasMaxLength(200).HasColumnName("billing_name");

            entity.HasIndex(e => e.Email).IsUnique().HasDatabaseName("ix_users_email");
        });

        // Feature 017 (data-model, skill pagamento-asaas): subscriptions, orders, webhook events and saved cards.
        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.HasKey(e => e.SubscriptionId).HasName("subscriptions_pkey");
            entity.ToTable("subscriptions");

            entity.Property(e => e.SubscriptionId).HasColumnName("subscription_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.PlanKey).IsRequired().HasMaxLength(20).HasColumnName("plan_key");
            entity.Property(e => e.BillingCycle).IsRequired().HasMaxLength(10).HasDefaultValue(Subscription.CYCLE_MONTHLY).HasColumnName("billing_cycle");
            entity.Property(e => e.Value).HasColumnType("numeric(12,2)").HasColumnName("value");
            entity.Property(e => e.PaymentMethod).HasMaxLength(20).HasColumnName("payment_method");
            entity.Property(e => e.CardBrand).HasMaxLength(20).HasColumnName("card_brand");
            entity.Property(e => e.CardLast4).HasMaxLength(4).IsFixedLength().HasColumnName("card_last4");
            entity.Property(e => e.Status).HasConversion<short>().HasColumnName("status");
            entity.Property(e => e.GatewaySubscriptionId).HasMaxLength(64).HasColumnName("gateway_subscription_id");
            entity.Property(e => e.CurrentPeriodStart).HasColumnType("timestamp without time zone").HasColumnName("current_period_start");
            entity.Property(e => e.CurrentPeriodEnd).HasColumnType("timestamp without time zone").HasColumnName("current_period_end");
            entity.Property(e => e.NextDueDate).HasColumnType("date").HasColumnName("next_due_date");
            entity.Property(e => e.ScheduledPlanKey).HasMaxLength(20).HasColumnName("scheduled_plan_key");
            entity.Property(e => e.CancelAtPeriodEnd).HasDefaultValue(false).HasColumnName("cancel_at_period_end");
            entity.Property(e => e.OverdueSince).HasColumnType("timestamp without time zone").HasColumnName("overdue_since");
            entity.Property(e => e.OverdueNotices).HasDefaultValue((short)0).HasColumnName("overdue_notices");
            entity.Property(e => e.CanceledAt).HasColumnType("timestamp without time zone").HasColumnName("canceled_at");
            entity.Property(e => e.EndsAt).HasColumnType("timestamp without time zone").HasColumnName("ends_at");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnType("timestamp without time zone").HasColumnName("updated_at");
            entity.Ignore(e => e.IsInForce);

            // At most one subscription in force (Active = 2, Overdue = 3) per account.
            entity.HasIndex(e => e.UserId).IsUnique().HasFilter("status IN (2, 3)").HasDatabaseName("ux_subscriptions_user_in_force");
            entity.HasIndex(e => e.GatewaySubscriptionId).IsUnique().HasFilter("gateway_subscription_id IS NOT NULL")
                .HasDatabaseName("ux_subscriptions_gateway_subscription_id");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_subscription");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.OrderId).HasName("orders_pkey");
            entity.ToTable("orders");

            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.SubscriptionId).HasColumnName("subscription_id");
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(20).HasColumnName("kind");
            entity.Property(e => e.PlanKey).IsRequired().HasMaxLength(20).HasColumnName("plan_key");
            entity.Property(e => e.BillingCycle).HasMaxLength(10).HasColumnName("billing_cycle");
            entity.Property(e => e.ListAmount).HasColumnType("numeric(12,2)").HasColumnName("list_amount");
            entity.Property(e => e.ProrationCredit).HasColumnType("numeric(12,2)").HasDefaultValue(0m).HasColumnName("proration_credit");
            entity.Property(e => e.Amount).HasColumnType("numeric(12,2)").HasColumnName("amount");
            entity.Property(e => e.PaymentMethod).HasMaxLength(20).HasColumnName("payment_method");
            entity.Property(e => e.PaymentStatus).HasConversion<short>().HasColumnName("payment_status");
            entity.Property(e => e.GatewayPaymentId).HasMaxLength(64).HasColumnName("gateway_payment_id");
            entity.Property(e => e.CardBrand).HasMaxLength(20).HasColumnName("card_brand");
            entity.Property(e => e.CardLast4).HasMaxLength(4).IsFixedLength().HasColumnName("card_last4");
            entity.Property(e => e.PaidWithSavedCard).HasDefaultValue(false).HasColumnName("paid_with_saved_card");
            entity.Property(e => e.SavedCardOnOrder).HasDefaultValue(false).HasColumnName("saved_card_on_order");
            entity.Property(e => e.DueDate).HasColumnType("date").HasColumnName("due_date");
            entity.Property(e => e.PixPayload).HasColumnName("pix_payload");
            entity.Property(e => e.PixQrImage).HasColumnName("pix_qr_image");
            entity.Property(e => e.BoletoDigitableLine).HasMaxLength(100).HasColumnName("boleto_digitable_line");
            entity.Property(e => e.PaidAt).HasColumnType("timestamp without time zone").HasColumnName("paid_at");
            entity.Property(e => e.AppliedAt).HasColumnType("timestamp without time zone").HasColumnName("applied_at");
            entity.Property(e => e.ApplyAt).HasColumnType("timestamp without time zone").HasColumnName("apply_at");
            entity.Property(e => e.StatusCheckedAt).HasColumnType("timestamp without time zone").HasColumnName("status_checked_at");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnType("timestamp without time zone").HasColumnName("updated_at");

            entity.HasIndex(e => new { e.UserId, e.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_orders_user_created");
            entity.HasIndex(e => e.GatewayPaymentId).IsUnique().HasFilter("gateway_payment_id IS NOT NULL")
                .HasDatabaseName("ux_orders_gateway_payment_id");
            entity.HasIndex(e => e.ApplyAt).HasFilter("apply_at IS NOT NULL AND applied_at IS NULL")
                .HasDatabaseName("ix_orders_apply_at_pending");
            // Double-click lock: one pending (2) charge per account and kind.
            entity.HasIndex(e => new { e.UserId, e.Kind }).IsUnique().HasFilter("payment_status = 2")
                .HasDatabaseName("ux_orders_user_kind_pending");
            entity.HasIndex(e => e.SubscriptionId).HasDatabaseName("ix_orders_subscription_id");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_order");

            entity.HasOne(d => d.Subscription).WithMany()
                .HasForeignKey(d => d.SubscriptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_subscription_order");
        });

        modelBuilder.Entity<PaymentEvent>(entity =>
        {
            entity.HasKey(e => e.PaymentEventId).HasName("payment_events_pkey");
            entity.ToTable("payment_events");

            entity.Property(e => e.PaymentEventId).HasColumnName("payment_event_id");
            entity.Property(e => e.GatewayEventId).IsRequired().HasMaxLength(100).HasColumnName("gateway_event_id");
            entity.Property(e => e.Event).IsRequired().HasMaxLength(60).HasColumnName("event");
            entity.Property(e => e.GatewayPaymentId).HasMaxLength(64).HasColumnName("gateway_payment_id");
            entity.Property(e => e.ReceivedAt).HasColumnType("timestamp without time zone").HasColumnName("received_at");
            entity.Property(e => e.ProcessedAt).HasColumnType("timestamp without time zone").HasColumnName("processed_at");
            entity.Property(e => e.Result).HasMaxLength(30).HasColumnName("result");

            entity.HasIndex(e => e.GatewayEventId).IsUnique().HasDatabaseName("ux_payment_events_gateway_event_id");
            entity.HasIndex(e => e.GatewayPaymentId).HasDatabaseName("ix_payment_events_gateway_payment_id");
        });

        modelBuilder.Entity<UserSavedCard>(entity =>
        {
            entity.HasKey(e => e.SavedCardId).HasName("user_saved_cards_pkey");
            entity.ToTable("user_saved_cards");

            entity.Property(e => e.SavedCardId).HasColumnName("saved_card_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.GatewayCustomerId).IsRequired().HasMaxLength(64).HasColumnName("gateway_customer_id");
            entity.Property(e => e.TokenEncrypted).IsRequired().HasMaxLength(512).HasColumnName("token_encrypted");
            entity.Property(e => e.Brand).HasMaxLength(20).HasColumnName("brand");
            entity.Property(e => e.Last4).HasMaxLength(4).IsFixedLength().HasColumnName("last4");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.UpdatedAt).HasColumnType("timestamp without time zone").HasColumnName("updated_at");

            entity.HasIndex(e => e.UserId).IsUnique().HasDatabaseName("ux_user_saved_cards_user_id");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_saved_card");
        });

        modelBuilder.Entity<PasswordResetToken>(entity =>
        {
            entity.HasKey(e => e.PasswordResetTokenId).HasName("password_reset_tokens_pkey");
            entity.ToTable("password_reset_tokens");

            entity.Property(e => e.PasswordResetTokenId).HasColumnName("password_reset_token_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(64).HasColumnName("token_hash");
            entity.Property(e => e.ExpiresAt).HasColumnType("timestamp without time zone").HasColumnName("expires_at");
            entity.Property(e => e.UsedAt).HasColumnType("timestamp without time zone").HasColumnName("used_at");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");

            entity.HasIndex(e => e.TokenHash).IsUnique().HasDatabaseName("ix_password_reset_tokens_token_hash");

            entity.HasOne(d => d.User).WithMany(p => p.PasswordResetTokens)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_password_reset_token");
        });

        // Feature 010 (data-model): e-mail confirmation tokens of organizers and participants.
        modelBuilder.Entity<EmailConfirmationToken>(entity =>
        {
            entity.HasKey(e => e.TokenId).HasName("email_confirmation_tokens_pkey");
            entity.ToTable("email_confirmation_tokens");

            entity.Property(e => e.TokenId).HasColumnName("token_id");
            entity.Property(e => e.Purpose).HasColumnName("purpose");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.Email).IsRequired().HasMaxLength(180).HasColumnName("email");
            entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(64).HasColumnName("token_hash");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnType("timestamp without time zone").HasColumnName("expires_at");
            entity.Property(e => e.UsedAt).HasColumnType("timestamp without time zone").HasColumnName("used_at");
            entity.Ignore(e => e.IsUsed);

            entity.HasIndex(e => e.TokenHash).IsUnique().HasDatabaseName("ix_email_confirmation_tokens_token_hash");
            entity.HasIndex(e => e.UserId).HasDatabaseName("ix_email_confirmation_tokens_user_id");
            entity.HasIndex(e => e.ClientId).HasDatabaseName("ix_email_confirmation_tokens_client_id");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_email_confirmation_token");

            entity.HasOne(d => d.Client).WithMany()
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_email_confirmation_token");
        });

        // Feature 010 (data-model): invites by e-mail, one per e-mail per campaign.
        modelBuilder.Entity<EmailInvite>(entity =>
        {
            entity.HasKey(e => e.InviteId).HasName("email_invites_pkey");
            entity.ToTable("email_invites");

            entity.Property(e => e.InviteId).HasColumnName("invite_id");
            entity.Property(e => e.CampaignId).HasColumnName("campaign_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.EntryId).HasColumnName("entry_id");
            entity.Property(e => e.Email).IsRequired().HasMaxLength(180).HasColumnName("email");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.RegisteredClientId).HasColumnName("registered_client_id");

            entity.HasIndex(e => new { e.CampaignId, e.Email })
                .IsUnique()
                .HasDatabaseName("ux_email_invites_campaign_email");
            entity.HasIndex(e => e.ClientId).HasDatabaseName("ix_email_invites_client_id");

            entity.HasOne(d => d.Campaign).WithMany()
                .HasForeignKey(d => d.CampaignId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_email_invite");

            entity.HasOne(d => d.Client).WithMany()
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_email_invite");

            // Invite-by-e-mail entry (51) that credited the points; no navigation.
            entity.HasOne<CampaignEntry>().WithMany()
                .HasForeignKey(d => d.EntryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_campaign_entry_email_invite");
        });

        // Feature 013 (data-model): personal access tokens of the organizers (MCP). Only the SHA-256 is stored.
        modelBuilder.Entity<PersonalAccessToken>(entity =>
        {
            entity.HasKey(e => e.PatId).HasName("personal_access_tokens_pkey");
            entity.ToTable("personal_access_tokens");

            entity.Property(e => e.PatId).HasColumnName("pat_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Name).IsRequired().HasMaxLength(60).HasColumnName("name");
            entity.Property(e => e.TokenPrefix).IsRequired().HasMaxLength(16).HasColumnName("token_prefix");
            entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(64).HasColumnName("token_hash");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnType("timestamp without time zone").HasColumnName("expires_at");
            entity.Property(e => e.LastUsedAt).HasColumnType("timestamp without time zone").HasColumnName("last_used_at");
            entity.Property(e => e.RevokedAt).HasColumnType("timestamp without time zone").HasColumnName("revoked_at");
            entity.Property(e => e.ExpiryNoticeSentAt).HasColumnType("timestamp without time zone").HasColumnName("expiry_notice_sent_at");
            entity.Ignore(e => e.IsRevoked);

            entity.HasIndex(e => e.TokenHash).IsUnique().HasDatabaseName("ix_personal_access_tokens_token_hash");
            entity.HasIndex(e => e.UserId).HasDatabaseName("ix_personal_access_tokens_user_id");

            entity.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_personal_access_token");
        });

        // Feature 016 (data-model): implicit team of every user, members, write permission per brand, invites.
        modelBuilder.Entity<TeamMember>(entity =>
        {
            entity.HasKey(e => e.TeamMemberId).HasName("team_members_pkey");
            entity.ToTable("team_members");

            entity.Property(e => e.TeamMemberId).HasColumnName("team_member_id");
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.MemberUserId).HasColumnName("member_user_id");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.InviteId).HasColumnName("invite_id");

            entity.HasIndex(e => new { e.OwnerUserId, e.MemberUserId })
                .IsUnique()
                .HasDatabaseName("ux_team_members_owner_member");
            entity.HasIndex(e => e.MemberUserId).HasDatabaseName("ix_team_members_member");

            entity.HasOne(d => d.Owner).WithMany()
                .HasForeignKey(d => d.OwnerUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_team_member_owner");

            entity.HasOne(d => d.Member).WithMany()
                .HasForeignKey(d => d.MemberUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_team_member");

            entity.HasOne<TeamInvite>().WithMany()
                .HasForeignKey(d => d.InviteId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_team_invite_team_member");
        });

        modelBuilder.Entity<BrandWritePermission>(entity =>
        {
            entity.HasKey(e => e.BrandWritePermissionId).HasName("brand_write_permissions_pkey");
            entity.ToTable("brand_write_permissions");

            entity.Property(e => e.BrandWritePermissionId).HasColumnName("brand_write_permission_id");
            entity.Property(e => e.BrandId).HasColumnName("brand_id");
            entity.Property(e => e.MemberUserId).HasColumnName("member_user_id");
            entity.Property(e => e.GrantedAt).HasColumnType("timestamp without time zone").HasColumnName("granted_at");

            entity.HasIndex(e => new { e.BrandId, e.MemberUserId })
                .IsUnique()
                .HasDatabaseName("ux_brand_write_permissions");
            entity.HasIndex(e => e.MemberUserId).HasDatabaseName("ix_brand_write_permissions_member");

            entity.HasOne<Brand>().WithMany()
                .HasForeignKey(d => d.BrandId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_brand_write_permission");

            entity.HasOne<User>().WithMany()
                .HasForeignKey(d => d.MemberUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_brand_write_permission");
        });

        modelBuilder.Entity<TeamInvite>(entity =>
        {
            entity.HasKey(e => e.TeamInviteId).HasName("team_invites_pkey");
            entity.ToTable("team_invites");

            entity.Property(e => e.TeamInviteId).HasColumnName("team_invite_id");
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.Kind).HasColumnName("kind");
            entity.Property(e => e.Email).HasMaxLength(180).HasColumnName("email");
            entity.Property(e => e.TokenHash).IsRequired().HasMaxLength(64).HasColumnName("token_hash");
            entity.Property(e => e.TokenPrefix).IsRequired().HasMaxLength(16).HasColumnName("token_prefix");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.MaxUses).HasColumnName("max_uses");
            entity.Property(e => e.UseCount).HasDefaultValue(0).HasColumnName("use_count");
            entity.Property(e => e.ExpiresAt).HasColumnType("timestamp without time zone").HasColumnName("expires_at");
            entity.Property(e => e.CreatedAt).HasColumnType("timestamp without time zone").HasColumnName("created_at");
            entity.Property(e => e.AcceptedAt).HasColumnType("timestamp without time zone").HasColumnName("accepted_at");
            entity.Property(e => e.RevokedAt).HasColumnType("timestamp without time zone").HasColumnName("revoked_at");
            entity.Ignore(e => e.IsEmailInvite);
            entity.Ignore(e => e.KindName);

            entity.HasIndex(e => e.TokenHash).IsUnique().HasDatabaseName("ux_team_invites_token_hash");
            // One pending e-mail invite per address and owner (resending replaces the previous one).
            entity.HasIndex(e => new { e.OwnerUserId, e.Email })
                .IsUnique()
                .HasFilter("kind = 1 AND status = 1")
                .HasDatabaseName("ux_team_invites_owner_email_pending");
            entity.HasIndex(e => e.OwnerUserId).HasDatabaseName("ix_team_invites_owner");

            entity.HasOne(d => d.Owner).WithMany()
                .HasForeignKey(d => d.OwnerUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_user_team_invite");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
