import { useRef, useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate, useSearchParams } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faEnvelope, faKey, faSignInAlt, faUserPlus } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from "../../hooks/useAuth";
import { afterAuthPath } from "../../Services/pendingInvite";
import PasswordInput from "../../Components/PasswordInput";
import BrandLogo from "../../Components/BrandLogo";
import { EMAIL_PATTERN, authErrorMessage, safeReturnUrl } from "../../Components/accountMessages";
import { Alert, Button, Card, CardContent, Input, PageContainer } from "../../Components/ui";

interface LoginErrors {
    email?: string;
    password?: string;
}

const LoginPage = () => {
    const { t } = useTranslation();
    const { login, loading, isAuthenticated } = useAuth();
    const navigate = useNavigate();
    const [queryParams] = useSearchParams();
    const rawReturnUrl = queryParams.get("returnUrl");
    const returnUrl = safeReturnUrl(rawReturnUrl);
    // Feature 016: "Criar conta" keeps the way back (e.g. to a team invite).
    const registerUrl = rawReturnUrl && returnUrl === rawReturnUrl
        ? `/account/new-account?returnUrl=${encodeURIComponent(returnUrl)}`
        : "/account/new-account";

    const [email, setEmail] = useState<string>(() => (queryParams.get("email") ?? "").trim());
    const [password, setPassword] = useState<string>("");
    const [fieldErrors, setFieldErrors] = useState<LoginErrors>({});
    const [serverError, setServerError] = useState<string | null>(null);

    const emailRef = useRef<HTMLInputElement>(null);
    const passwordRef = useRef<HTMLInputElement>(null);

    const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        setServerError(null);
        const trimmedEmail = email.trim();
        if (!trimmedEmail) {
            setFieldErrors({ email: t('account.errors.emailRequired') });
            emailRef.current?.focus();
            return;
        }
        if (!EMAIL_PATTERN.test(trimmedEmail)) {
            setFieldErrors({ email: t('account.errors.emailInvalid') });
            emailRef.current?.focus();
            return;
        }
        if (!password) {
            setFieldErrors({ password: t('account.errors.passwordRequired') });
            passwordRef.current?.focus();
            return;
        }
        setFieldErrors({});
        const result = await login({ email: trimmedEmail, password });
        if (result.sucesso) {
            // A team invite kept by /invite/:token in this browser wins over the default target.
            navigate(afterAuthPath(returnUrl), { replace: true });
        } else {
            // Any login failure answers 401 with the same generic message (FR-010).
            setServerError(authErrorMessage(t, result, { 401: 'account.errors.invalidCredentials' }));
            setPassword("");
            passwordRef.current?.focus();
        }
    };

    if (isAuthenticated && !loading) {
        return <Navigate to={afterAuthPath(returnUrl)} replace />;
    }

    return (
        <PageContainer variant="narrow">
            <BrandLogo className="mx-auto mb-8 h-10" />
            <Card as="section" aria-labelledby="login-title">
                <CardContent className="flex flex-col gap-6">
                    <div className="text-center">
                        <h1 id="login-title" tabIndex={-1} className="font-display text-2xl font-bold focus:outline-none">{t('account.login.title')}</h1>
                        <p className="mt-1 text-sm text-muted-foreground">{t('account.login.instruction')}</p>
                    </div>

                    <form noValidate onSubmit={handleSubmit} aria-labelledby="login-title" className="flex flex-col gap-4">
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
                            id="login-email"
                            type="email"
                            autoComplete="email"
                            inputMode="email"
                            required
                            label={t('account.fields.emailLabel')}
                            leftIcon={<FontAwesomeIcon icon={faEnvelope} />}
                            placeholder={t('account.fields.emailPlaceholder')}
                            value={email}
                            error={fieldErrors.email}
                            onChange={(e) => setEmail(e.target.value)}
                        />
                        <PasswordInput
                            ref={passwordRef}
                            id="login-password"
                            autoComplete="current-password"
                            required
                            label={t('account.fields.passwordLabel')}
                            placeholder={t('account.fields.passwordPlaceholder')}
                            value={password}
                            error={fieldErrors.password}
                            onChange={(e) => setPassword(e.target.value)}
                        />
                        <Button
                            type="submit"
                            variant="primary"
                            size="lg"
                            fullWidth
                            loading={loading}
                            loadingText={t('loading')}
                            leftIcon={<FontAwesomeIcon icon={faSignInAlt} aria-hidden="true" />}
                        >
                            {t('account.login.submit')}
                        </Button>
                    </form>

                    <div className="flex flex-col gap-2 border-t border-border pt-4 sm:flex-row sm:justify-between">
                        <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faKey} aria-hidden="true" />}>
                            <Link to="/account/recovery-password">{t('account.login.forgotPassword')}</Link>
                        </Button>
                        <Button asChild variant="outline" leftIcon={<FontAwesomeIcon icon={faUserPlus} aria-hidden="true" />}>
                            <Link to={registerUrl}>{t('account.login.createAccount')}</Link>
                        </Button>
                    </div>
                </CardContent>
            </Card>
        </PageContainer>
    );
};

export default LoginPage;
