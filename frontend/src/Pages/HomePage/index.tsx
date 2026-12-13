import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faArrowRight } from "@fortawesome/free-solid-svg-icons";
import Footer from "../../Components/Footer";
import { cn } from "../../Components/ui/cn";
import Hero from "./Hero";
import Features, { HowItWorks } from "./Features";
import PricingSection from "./PricingSection";

/** Final CTA band (docs/design/components.md §29). */
const FinalCta = () => {
    const { t } = useTranslation();
    return (
        <section aria-labelledby="cta-title" className="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 lg:px-8">
            <div className="flex flex-col items-start gap-6 rounded-xl bg-brand-gradient-warm p-8 text-on-gradient md:flex-row md:items-center md:justify-between lg:p-12">
                <div>
                    <h2 id="cta-title" className="font-display text-3xl font-bold">{t('homeLanding.cta.title')}</h2>
                    <p className="mt-2 font-medium text-on-gradient">{t('homeLanding.cta.subtitle')}</p>
                </div>
                {/* Dark pill over the warm gradient; the focus ring is the inverse one (components.md §18.3). */}
                <Link
                    to="/campaigns/new"
                    className={cn(
                        'inline-flex min-h-13 shrink-0 items-center gap-2 rounded-md bg-background px-6 text-lg font-semibold text-foreground',
                        'transition-colors duration-150 hover:bg-surface',
                        'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring-inverse',
                    )}
                >
                    {t('homeLanding.hero.ctaPrimary')}
                    <FontAwesomeIcon icon={faArrowRight} aria-hidden="true" />
                </Link>
            </div>
        </section>
    );
};

const HomePage = () => {
    return (
        <>
            <Hero />
            <HowItWorks />
            <Features />
            <PricingSection />
            <FinalCta />
            <Footer />
        </>
    );
};

export default HomePage;
