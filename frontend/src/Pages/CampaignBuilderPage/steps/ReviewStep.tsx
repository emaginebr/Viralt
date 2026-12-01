import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faAsterisk, faCircleCheck, faLock, faPen, faRotate } from '@fortawesome/free-solid-svg-icons';
import { Alert } from '../../../Components/ui/Alert';
import { Badge } from '../../../Components/ui/Badge';
import { Button } from '../../../Components/ui/Button';
import { entryTypeKey } from '../../../Components/CampaignStatusBadge';
import type { CampaignBuilderFormState } from '../../../types/campaignBuilder';
import type { BuilderStepId, ReviewPending } from '../formState';

interface ReviewRowProps {
  label: ReactNode;
  children: ReactNode;
}

const ReviewRow = ({ label, children }: ReviewRowProps) => (
  // Label | value side by side from @lg/form (step card width, builder-layout.md §4.7).
  <div className="grid gap-1 py-2 @lg/form:grid-cols-[10rem_minmax(0,1fr)] @lg/form:gap-4">
    <dt className="min-w-0 text-sm font-semibold text-muted-foreground">{label}</dt>
    <dd className="min-w-0 break-words [overflow-wrap:anywhere]">{children}</dd>
  </div>
);

const Swatch = ({ color, emptyLabel }: { color: string; emptyLabel?: string }) =>
  !color && emptyLabel ? (
    <span className="inline-flex items-center gap-2 text-sm">
      <span aria-hidden="true" className="inline-block size-4 rounded-sm bg-brand-gradient ring-1 ring-foreground/20" />
      {emptyLabel}
    </span>
  ) : (
    <span className="inline-flex items-center gap-2 font-mono text-sm uppercase">
      <span
        aria-hidden="true"
        className="inline-block size-4 rounded-sm ring-1 ring-foreground/20"
        style={{ backgroundColor: color }}
      />
      {color}
    </span>
  );

/** Id of the pendency list (the Publish button points to it with aria-describedby). */
export const REVIEW_PENDING_ID = 'review-pending';

export interface ReviewStepProps {
  form: CampaignBuilderFormState;
  pendings: ReviewPending[];
  /** Goes to a step ("Editar" buttons and pendency links). */
  onEdit: (step: BuilderStepId) => void;
}

const linkClasses =
  'inline-flex min-h-11 cursor-pointer items-center rounded-sm text-left font-semibold underline underline-offset-2 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring';

/**
 * Step "Revisar e publicar": one summary per step, each with "Editar", and the pendencies that block
 * publishing as links to the step that fixes them (contracts/builder-ui.md §1).
 */
const ReviewStep = ({ form, pendings, onEdit }: ReviewStepProps) => {
  const { t } = useTranslation();
  const { basic, login, appearance, settings, entryItems, prizeItems } = form;
  const notSet = <em className="text-muted-foreground">{t('shared.notSet')}</em>;
  const yesNo = (value: boolean) => (value ? t('shared.yes') : t('shared.no'));
  const required = (value: boolean) => (value ? t('campaignBuilder.review.required') : t('campaignBuilder.review.notRequired'));
  const stepLabel = (id: BuilderStepId) => t(`campaignBuilder.steps.${id}`);

  const section = (id: Exclude<BuilderStepId, 'review'>, heading: ReactNode, body: ReactNode) => (
    <section aria-labelledby={`review-${id}`} className="border-t border-border pt-4 first-of-type:border-t-0 first-of-type:pt-0">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 id={`review-${id}`} className="font-display text-lg font-bold">{heading}</h3>
        <Button
          variant="ghost"
          size="sm"
          onClick={() => onEdit(id)}
          aria-label={t('campaignBuilder.review.editNamed', { step: stepLabel(id) })}
          leftIcon={<FontAwesomeIcon icon={faPen} aria-hidden="true" />}
        >
          {t('campaignBuilder.review.edit')}
        </Button>
      </div>
      {body}
    </section>
  );

  return (
    <>
      {pendings.length > 0 ? (
        <Alert variant="danger" title={t('campaignBuilder.review.pendingTitle', { count: pendings.length })}>
          <ul id={REVIEW_PENDING_ID} className="flex flex-col">
            {pendings.map((pending) => (
              <li key={pending.key}>
                <button type="button" className={linkClasses} onClick={() => onEdit(pending.step)}>
                  {t(`campaignBuilder.review.pending.${pending.key}`)}
                </button>
              </li>
            ))}
          </ul>
        </Alert>
      ) : (
        <p className="flex items-center gap-2 rounded-md bg-success-subtle px-4 py-3 text-sm font-semibold text-success">
          <FontAwesomeIcon icon={faCircleCheck} aria-hidden="true" />
          {t('campaignBuilder.review.ready')}
        </p>
      )}

      {section('basic', stepLabel('basic'), (
        <dl className="mt-2 divide-y divide-border">
          <ReviewRow label={t('campaignBuilder.basic.title')}>{basic.title || notSet}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.basic.descriptionLabel')}>{basic.description || notSet}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.basic.startDate')}>{basic.startTime || notSet}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.basic.endDate')}>{basic.endTime || notSet}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.basic.timezone')}>{basic.timezone || notSet}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.basic.entryType')}>{t(entryTypeKey(basic.entryType))}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.basic.winnerCount')}><span className="tabular-nums">{basic.winnerCount}</span></ReviewRow>
          {basic.password && <ReviewRow label={t('campaignBuilder.review.passwordProtected')}>{t('shared.yes')}</ReviewRow>}
        </dl>
      ))}

      {section('entries', (
        <>{stepLabel('entries')} <span className="text-muted-foreground tabular-nums">({entryItems.length})</span></>
      ), entryItems.length === 0 ? (
        <p className="mt-2 text-muted-foreground">{t('campaignBuilder.review.noEntries')}</p>
      ) : (
        <ol className="mt-2 divide-y divide-border">
          {entryItems.map((item, index) => (
            <li key={item.key} className="flex flex-wrap items-center gap-2 py-2">
              <span className="font-semibold break-words">
                <span className="text-muted-foreground tabular-nums">{index + 1}.</span>{' '}
                {item.title.trim() || t('campaignBuilder.entries.untitled', { number: index + 1 })}
              </span>
              {Number.isFinite(item.entries) && (
                <span className="tabular-nums">{t('campaignBuilder.entries.summaryPoints', { count: item.entries })}</span>
              )}
              {item.daily && (
                <Badge variant="info" icon={<FontAwesomeIcon icon={faRotate} />}>{t('campaignBuilder.entries.fields.daily')}</Badge>
              )}
              {item.mandatory && (
                <Badge variant="primary" icon={<FontAwesomeIcon icon={faAsterisk} />}>{t('campaignBuilder.entries.fields.mandatory')}</Badge>
              )}
              {!item.mandatory && item.unlockAfterPoints > 0 && (
                <Badge variant="neutral" icon={<FontAwesomeIcon icon={faLock} />}>
                  {t('campaignBuilder.entries.summaryUnlock', { count: item.unlockAfterPoints })}
                </Badge>
              )}
            </li>
          ))}
        </ol>
      ))}

      {section('prizes', t('campaignBuilder.review.prizesCount', { count: prizeItems.length }), prizeItems.length === 0 ? (
        <p className="mt-2 text-muted-foreground">{t('campaignBuilder.review.noPrizes')}</p>
      ) : (
        <ul className="mt-2 list-disc pl-5">
          {prizeItems.map((p, i) => (
            <li key={p.key}>
              {p.title || t('campaignBuilder.prizes.prizeNumber', { number: i + 1 })}
              {' — '}
              <span className="tabular-nums">{t('campaignBuilder.review.quantity', { count: p.quantity })}</span>
            </li>
          ))}
        </ul>
      ))}

      {section('login', stepLabel('login'), (
        <dl className="mt-2 divide-y divide-border">
          <ReviewRow label={t('campaignBuilder.login.nameRequired')}>{required(login.nameRequired)}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.login.emailRequired')}>{required(login.emailRequired)}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.login.phoneRequired')}>{required(login.phoneRequired)}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.review.emailVerification')}>{required(login.requireEmailVerification)}</ReviewRow>
        </dl>
      ))}

      {section('appearance', stepLabel('appearance'), (
        <dl className="mt-2 divide-y divide-border">
          <ReviewRow label={t('campaignBuilder.appearance.primaryColor')}><Swatch color={appearance.themePrimaryColor} /></ReviewRow>
          <ReviewRow label={t('campaignBuilder.appearance.secondaryColor')}><Swatch color={appearance.themeSecondaryColor} /></ReviewRow>
          <ReviewRow label={t('campaignBuilder.appearance.backgroundColor')}><Swatch color={appearance.themeBgColor} emptyLabel={t('campaignBuilder.appearance.brandDefault')} /></ReviewRow>
          {appearance.themeFont && <ReviewRow label={t('campaignBuilder.appearance.font')}>{appearance.themeFont}</ReviewRow>}
          {appearance.logoImage && <ReviewRow label={t('campaignBuilder.appearance.logo')}>{appearance.logoImage}</ReviewRow>}
          {appearance.customCss && (
            <ReviewRow label={t('campaignBuilder.appearance.customCss')}>
              {t('campaignBuilder.review.customCssChars', { count: appearance.customCss.length })}
            </ReviewRow>
          )}
        </dl>
      ))}

      {section('settings', stepLabel('settings'), (
        <dl className="mt-2 divide-y divide-border">
          {settings.termsUrl && <ReviewRow label={t('campaignBuilder.settings.termsUrl')}>{settings.termsUrl}</ReviewRow>}
          {settings.redirectUrl && <ReviewRow label={t('campaignBuilder.settings.redirectUrl')}>{settings.redirectUrl}</ReviewRow>}
          {settings.geoCountries && <ReviewRow label={t('campaignBuilder.settings.geoCountries')}>{settings.geoCountries}</ReviewRow>}
          <ReviewRow label={t('campaignBuilder.settings.blockVpn')}>{yesNo(settings.blockVpn)}</ReviewRow>
          <ReviewRow label={t('campaignBuilder.settings.welcomeEmail')}>
            {settings.welcomeEmailEnabled ? t('shared.enabled') : t('shared.disabled')}
          </ReviewRow>
          {settings.gaTrackingId && <ReviewRow label="GA">{settings.gaTrackingId}</ReviewRow>}
          {settings.fbPixelId && <ReviewRow label="Facebook Pixel">{settings.fbPixelId}</ReviewRow>}
          {settings.tiktokPixelId && <ReviewRow label="TikTok Pixel">{settings.tiktokPixelId}</ReviewRow>}
          {settings.gtmId && <ReviewRow label="GTM">{settings.gtmId}</ReviewRow>}
        </dl>
      ))}
    </>
  );
};

export default ReviewStep;
