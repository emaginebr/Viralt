import { useRef, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faArrowLeft, faEnvelope, faPaperPlane } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from "../../hooks/useAuth";
import { EMAIL_PATTERN, authErrorMessage } from "../../Components/accountMessages";
import BrandLogo from "../../Components/BrandLogo";
import { Alert, Button, Card, CardContent, Input, PageContainer } from "../../Components/ui";

/**
 * Password recovery: asks `forgot-password` for the reset link. The answer is always the same
 * generic message, whether the e-mail exists or not (the screen never says which).
 */
const RecoveryPage = () => {
    const { t } = useTranslation();
    const { forgotPassword } = useAuth();

    const [email, setEmail] = useState<string>("");
    const [emailError, setEmailError] = useState<string | null>(null);
    const [serverError, setServerError] = useState<string | null>(null);
    const [sent, setSent] = useState<boolean>(false);
    const [submitting, setSubmitting] = useState<boolean>(false);
    const emailRef = useRef<HTMLInputElement>(null);

    const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        setServerError(null);
        const trimmedEmail = email.trim();
        if (!trimmedEmail || !EMAIL_PATTERN.test(trimmedEmail)) {
            setEmailError(t(trimmedEmail ? 'account.errors.emailInvalid' : 'account.errors.emailRequired'));
            emailRef.current?.focus();
            return;
        }
        setEmailError(null);
        setSubmitting(true);
        const result = await forgotPassword({ email: trimmedEmail });
        setSubmitting(false);
        if (result.sucesso) {
            setSent(true);
        } else {
            setServerError(authErrorMessage(t, result));
        }
    };

    return (
        <PageContainer variant="narrow">
            <BrandLogo className="mx-auto mb-8 h-10" />
            <Card as="section" aria-labelledby="recovery-title">
                <CardContent className="flex flex-col gap-6">
                    <div className="text-center">
                        <h1 id="recovery-title" tabIndex={-1} className="font-display text-2xl font-bold focus:outline-none">
                            {t('account.recovery.title')}
                        </h1>
                        <p className="mt-1 text-sm text-muted-foreground">{t('account.recovery.instruction')}</p>
                    </div>

                    {/* Always mounted, so the confirmation is announced when it appears. */}
                    <div aria-live="polite">
                        {sent && (
                            <Alert variant="success" title={t('account.recovery.sent')}>
                                {t('account.recovery.sentHint')}
                            </Alert>
                        )}
                    </div>

                    {!sent && (
                        <form noValidate onSubmit={handleSubmit} aria-labelledby="recovery-title" className="flex flex-col gap-4">
                            {serverError && (
                                <Alert
                                    variant="danger"
                                    dismissible
                                    dismissLabel={t('shared.dismissAlert')}
                                    onDismiss={() => setServerError(null)}
                                >
                                    {serverError}
                                </Alert>
                            )}
                            <Input
                                ref={emailRef}
                                id="recovery-email"
                                type="email"
                                autoComplete="email"
                                inputMode="email"
                                required
                                label={t('account.fields.emailLabel')}
                                leftIcon={<FontAwesomeIcon icon={faEnvelope} />}
                                placeholder={t('account.fields.emailPlaceholder')}
                                value={email}
                                error={emailError}
                                onChange={(e) => setEmail(e.target.value)}
                            />
                            <Button
                                type="submit"
                                variant="primary"
                                size="lg"
                                fullWidth
                                loading={submitting}
                                loadingText={t('loading')}
                                leftIcon={<FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />}
                            >
                                {t('account.recovery.submit')}
                            </Button>
                        </form>
                    )}

                    <div className="flex justify-center border-t border-border pt-4">
                        <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
                            <Link to="/account/login">{t('account.recovery.backToLogin')}</Link>
                        </Button>
                    </div>
                </CardContent>
            </Card>
        </PageContainer>
    );
};

export default RecoveryPage;
