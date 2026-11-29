import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChevronDown, faGlobe } from '@fortawesome/free-solid-svg-icons';
import { getLangInfo, SUPPORTED_LANGUAGES } from "../i18n";
import { Button } from './ui/Button';
import { DropdownMenu } from './ui/DropdownMenu';
import { Select } from './ui/Select';
import { cn } from './ui/cn';

/** Language names are shown in their own language (autonyms), so they are not translated. */
const LANGUAGE_AUTONYMS: Record<string, string> = {
    pt: 'Português',
    en: 'English',
    es: 'Español',
};

/** pt first (default), then en and es. */
const getSupportedLanguages = () => SUPPORTED_LANGUAGES.map((code) => getLangInfo(code));

const flagUrl = (flag: string) => `${import.meta.env.BASE_URL}flags/${flag}`;

interface MenuLanguageProps {
    /** Trigger look: light top bar (default) or the dark sidebar/drawer. */
    tone?: 'default' | 'inverse';
    className?: string;
}

/** Language switcher for the top bar: DropdownMenu with radio items (docs/design/components.md §19). */
const MenuLanguage = ({ tone = 'default', className }: MenuLanguageProps) => {
    const { i18n, t } = useTranslation();
    const current = getLangInfo(i18n.resolvedLanguage || i18n.language);
    const currentName = LANGUAGE_AUTONYMS[current.code] ?? current.code;

    return (
        <DropdownMenu
            align="end"
            className="min-w-48"
            trigger={
                <Button
                    variant="ghost"
                    size="sm"
                    className={cn(
                        'group',
                        tone === 'inverse' &&
                            'text-secondary-foreground hover:bg-secondary-hover focus-visible:outline-ring-inverse',
                        className,
                    )}
                >
                    <FontAwesomeIcon icon={faGlobe} aria-hidden="true" />
                    <span aria-hidden="true">{current.code.toUpperCase()}</span>
                    <span className="sr-only">{t('layout.languageCurrent', { language: currentName })}</span>
                    <FontAwesomeIcon
                        icon={faChevronDown}
                        aria-hidden="true"
                        className="text-xs motion-safe:transition-transform group-data-[state=open]:rotate-180"
                    />
                </Button>
            }
            items={[
                { type: 'label', label: t('layout.language') },
                {
                    type: 'radio',
                    value: current.code,
                    onValueChange: (lng: string) => { i18n.changeLanguage(lng); },
                    options: getSupportedLanguages().map((lang) => ({
                        value: lang.code,
                        label: <span lang={lang.code}>{LANGUAGE_AUTONYMS[lang.code] ?? t(lang.nameKey)}</span>,
                        icon: <img src={flagUrl(lang.flag)} alt="" className="size-5 rounded-full object-cover" />,
                    })),
                },
            ]}
        />
    );
};

interface LanguageSelectProps {
    id?: string;
    className?: string;
}

/** Native `<select>` language switcher, used inside the mobile menu (docs/design/components.md §28). */
const LanguageSelect = ({ id = 'language-select', className }: LanguageSelectProps) => {
    const { i18n, t } = useTranslation();
    const current = getLangInfo(i18n.resolvedLanguage || i18n.language);

    return (
        <Select
            id={id}
            label={t('layout.language')}
            value={current.code}
            wrapperClassName={className}
            onChange={(e) => { i18n.changeLanguage(e.target.value); }}
            options={getSupportedLanguages().map((lang) => ({
                value: lang.code,
                label: LANGUAGE_AUTONYMS[lang.code] ?? t(lang.nameKey),
            }))}
        />
    );
};

export { MenuLanguage, LanguageSelect };