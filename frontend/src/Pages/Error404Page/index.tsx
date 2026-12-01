import { useTranslation } from "react-i18next";
import { Link } from "react-router-dom";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faArrowLeft, faCompass } from "@fortawesome/free-solid-svg-icons";
import BrandLogo from "../../Components/BrandLogo";
import { Button, cn, focusRing } from "../../Components/ui";

/** 404: Card `highlight` centered, with the brand logo above it (components.md §22). */
const Error404Page = () => {

    const { t } = useTranslation();
    const projectName = import.meta.env.VITE_PROJECT_NAME || 'Viralt';

    return (
        <main id="main" className="flex min-h-dvh flex-col items-center justify-center gap-8 px-4 py-10">
            <Link to="/" aria-label={projectName} className={cn('rounded-md', focusRing)}>
                <BrandLogo className="h-10" />
            </Link>
            <section
                aria-labelledby="error404-title"
                className="brand-edge flex w-full max-w-md flex-col items-center gap-4 rounded-xl p-8 text-center shadow-pop"
            >
                <span
                    aria-hidden="true"
                    className="grid size-14 place-items-center rounded-full bg-accent text-2xl text-accent-foreground shadow-pop-sm"
                >
                    <FontAwesomeIcon icon={faCompass} />
                </span>
                <h1 id="error404-title" className="font-display text-5xl font-bold tabular-nums">
                    404
                </h1>
                <p className="text-lg text-muted-foreground">{t('error404_message')}</p>
                <div className="perforation w-full" />
                <Button asChild variant="primary" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
                    <Link to="/">{t('error404_back_to_home')}</Link>
                </Button>
            </section>
        </main>
    );
};

export default Error404Page;
