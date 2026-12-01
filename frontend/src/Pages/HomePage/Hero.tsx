import { useState } from "react";
import { Link } from "react-router-dom";
import { Trans, useTranslation } from "react-i18next";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faArrowRight, faArrowTrendUp, faCircleCheck, faCirclePlay, faUserPlus } from '@fortawesome/free-solid-svg-icons';
import { faInstagram } from "@fortawesome/free-brands-svg-icons";
import BrandLogo from "../../Components/BrandLogo";
import { Button, Modal } from "../../Components/ui";

const HERO_VIDEO_ID = "Y7f98aduVJ8";
const AVATARS = [1, 2, 3, 4, 5];

interface IHeroStat {
    value: string;
    label: string;
}

const Hero = () => {

    const { t } = useTranslation();
    const [videoOpen, setVideoOpen] = useState<boolean>(false);

    const assetsBase = `${import.meta.env.BASE_URL}assets/img/`;

    const stats: IHeroStat[] = [
        { value: t('homeLanding.hero.stat1Value'), label: t('homeLanding.hero.stat1Label') },
        { value: t('homeLanding.hero.stat2Value'), label: t('homeLanding.hero.stat2Label') },
        { value: t('homeLanding.hero.stat3Value'), label: t('homeLanding.hero.stat3Label') },
    ];

    return (
        <section
            id="hero"
            aria-labelledby="hero-title"
            className="mx-auto grid w-full max-w-6xl items-center gap-12 px-4 py-12 sm:px-6 lg:grid-cols-2 lg:px-8 lg:py-20"
        >
            <div className="motion-safe:animate-fade-in">
                <p className="inline-flex items-center gap-2 rounded-full border border-border bg-surface px-3 py-1 text-sm font-semibold text-muted-foreground">
                    <span className="size-2 rounded-full bg-accent" aria-hidden="true" />
                    {t('homeLanding.hero.badge')}
                </p>

                <h1 id="hero-title" tabIndex={-1} className="mt-5 font-display text-4xl font-bold sm:text-5xl">
                    <Trans
                        i18nKey="homeLanding.hero.title"
                        components={{ mark: <span className="text-gradient-brand" /> }}
                    />
                </h1>

                <p className="mt-5 max-w-prose text-lg text-muted-foreground">{t('homeLanding.hero.subtitle')}</p>

                <div className="mt-8 flex flex-col gap-3 sm:flex-row">
                    <Button
                        asChild
                        size="lg"
                        pop
                        rightIcon={<FontAwesomeIcon icon={faArrowRight} aria-hidden="true" />}
                    >
                        <Link to="/campaigns/new">{t('homeLanding.hero.ctaPrimary')}</Link>
                    </Button>
                    <Button
                        variant="outline"
                        size="lg"
                        aria-haspopup="dialog"
                        leftIcon={<FontAwesomeIcon icon={faCirclePlay} aria-hidden="true" />}
                        onClick={() => setVideoOpen(true)}
                    >
                        {t('homeLanding.hero.ctaVideo')}
                    </Button>
                </div>

                <div className="mt-8 flex items-center gap-3">
                    <ul className="flex -space-x-3" aria-hidden="true">
                        {AVATARS.map((index) => (
                            <li key={index}>
                                <img
                                    src={`${assetsBase}avatar-${index}.webp`}
                                    alt=""
                                    width={40}
                                    height={40}
                                    className="size-10 rounded-full border-2 border-background object-cover"
                                />
                            </li>
                        ))}
                    </ul>
                    <p className="text-sm text-muted-foreground">{t('homeLanding.hero.socialProof')}</p>
                </div>

                <dl className="mt-10 grid max-w-md grid-cols-3 gap-4">
                    {stats.map((stat) => (
                        <div key={stat.label} className="flex flex-col">
                            <dt className="text-sm text-muted-foreground">{stat.label}</dt>
                            <dd className="order-first font-display text-3xl font-bold tabular-nums">{stat.value}</dd>
                        </div>
                    ))}
                </dl>
            </div>

            {/* Mini campaign built with the design system components, decorative (home.html). */}
            <div className="relative mx-auto w-full max-w-sm motion-safe:animate-pop-in" aria-hidden="true">
                <div className="absolute -right-4 -top-6 z-10 flex items-center gap-2 rounded-full bg-accent px-3 py-1.5 font-display text-sm font-semibold text-accent-foreground shadow-pop-sm motion-safe:animate-rise-in">
                    <FontAwesomeIcon icon={faArrowTrendUp} />
                    {t('homeLanding.hero.mockPoints')}
                </div>
                <div className="brand-edge rounded-xl p-5 shadow-pop">
                    <div className="flex items-center gap-2">
                        <BrandLogo variant="mark" alt="" className="h-6" />
                        <span className="min-w-0 truncate text-sm text-muted-foreground">{t('homeLanding.hero.mockBrand')}</span>
                    </div>
                    <p className="mt-2 font-display text-2xl font-bold">{t('homeLanding.hero.mockTitle')}</p>
                    <div className="mt-4 flex flex-col gap-2">
                        <div className="flex items-center gap-3 rounded-md bg-success-subtle p-2.5">
                            <FontAwesomeIcon icon={faInstagram} className="text-lg" />
                            <span className="flex-1 text-sm font-semibold">{t('homeLanding.hero.mockFollow')}</span>
                            <span className="inline-flex items-center gap-1 text-sm font-semibold text-success">
                                <FontAwesomeIcon icon={faCircleCheck} />
                                {t('homeLanding.hero.mockDone')}
                            </span>
                        </div>
                        <div className="flex items-center gap-3 rounded-md bg-surface-2 p-2.5">
                            <FontAwesomeIcon icon={faUserPlus} className="text-lg text-accent" />
                            <span className="flex-1 text-sm font-semibold">{t('homeLanding.hero.mockRefer')}</span>
                            <span className="rounded-full bg-accent px-2.5 py-0.5 font-display text-xs font-semibold text-accent-foreground">
                                {t('homeLanding.hero.mockPoints')}
                            </span>
                        </div>
                        <div className="mt-2 rounded-md bg-primary py-3 text-center font-semibold text-primary-foreground">
                            {t('homeLanding.hero.mockCta')}
                        </div>
                        <div className="mt-1 h-2 overflow-hidden rounded-full bg-muted">
                            <div className="h-full w-2/3 rounded-full bg-brand-gradient" />
                        </div>
                    </div>
                </div>
            </div>

            <Modal
                open={videoOpen}
                onOpenChange={setVideoOpen}
                title={t('homeLanding.hero.videoTitle')}
                closeLabel={t('shared.close')}
                size="lg"
            >
                {videoOpen &&
                    <div className="aspect-video w-full overflow-hidden rounded-md bg-overlay">
                        <iframe
                            src={`https://www.youtube-nocookie.com/embed/${HERO_VIDEO_ID}?autoplay=1&rel=0`}
                            title={t('homeLanding.hero.videoTitle')}
                            allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture"
                            allowFullScreen
                            className="size-full border-0"
                        />
                    </div>
                }
                <p className="mt-3 text-sm">
                    <a
                        href={`https://www.youtube.com/watch?v=${HERO_VIDEO_ID}`}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex min-h-11 items-center font-semibold text-link underline underline-offset-2 hover:text-link-hover"
                    >
                        {t('homeLanding.hero.videoExternal')}
                        <span className="sr-only"> ({t('homeLanding.newTab')})</span>
                    </a>
                </p>
            </Modal>
        </section>
    );
};

export default Hero;
