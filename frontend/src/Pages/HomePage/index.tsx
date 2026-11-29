import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faArrowRight } from "@fortawesome/free-solid-svg-icons";
import Footer from "../../Components/Footer";
import { Button } from "../../Components/ui";
import Hero from "./Hero";
import Features, { HowItWorks } from "./Features";

/** Final CTA band (docs/design/components.md §29). */
const FinalCta = () => {
    const { t } = useTranslation();
    return (
        <section aria-labelledby="cta-title" className="mx-auto w-full max-w-6xl px-4 py-16 sm:px-6 lg:px-8">
            <div className="flex flex-col items-start gap-6 rounded-xl bg-secondary p-8 text-secondary-foreground md:flex-row md:items-center md:justify-between lg:p-12">
                <div>
                    <h2 id="cta-title" className="font-display text-3xl font-extrabold">{t('homeLanding.cta.title')}</h2>
                    <p className="mt-2 text-secondary-muted-foreground">{t('homeLanding.cta.subtitle')}</p>
                </div>
                <Button
                    asChild
                    variant="accent"
                    size="lg"
                    pop
                    className="shrink-0 focus-visible:outline-ring-inverse!"
                    rightIcon={<FontAwesomeIcon icon={faArrowRight} aria-hidden="true" />}
                >
                    <Link to="/campaigns/new">{t('homeLanding.hero.ctaPrimary')}</Link>
                </Button>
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
            <FinalCta />
            <Footer />
        </>
    );
};

export default HomePage;
