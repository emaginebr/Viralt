import { useRef, useState, type FormEvent, type RefObject } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faArrowLeft, faEnvelope, faSave } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from "../../hooks/useAuth";
import { isValidPassword } from "../../types/auth";
import PasswordInput from "../../Components/PasswordInput";
import { authErrorMessage } from "../../Components/accountMessages";
import BrandLogo from "../../Components/BrandLogo";
import { Alert, Button, Card, CardContent, PageContainer } from "../../Components/ui";

type ResetField = 'newPassword' | 'confirmPassword';
type ResetErrors = Partial<Record<ResetField, string>>;

/**
 * `/account/reset-password?token=`: sets a new password with the single-use token of the e-mail
 * link (contracts/auth-api.md). An invalid, expired or used token answers 400 "Link inválido ou
 * expirado"; the screen then offers a new recovery link.
 */
const ResetPasswordPage = () => {
    const { t } = useTranslation();
    const navigate = useNavigate();
    const [queryParams] = useSearchParams();
    const token = (queryParams.get('token') || '').trim();
    const { resetPassword } = useAuth();

    const [newPassword, setNewPassword] = useState<string>("");
    const [confirmPassword, setConfirmPassword] = useState<string>("");
    const [errors, setErrors] = useState<ResetErrors>({});
    const [serverError, setServerError] = useState<string | null>(null);
    const [linkInvalid, setLinkInvalid] = useState<boolean>(false);
    const [submitting, setSubmitting] = useState<boolean>(false);

    const refs: Record<ResetField, RefObject<HTMLInputElement>> = {
        newPassword: useRef<HTMLInputElement>(null),
        confirmPassword: useRef<HTMLInputElement>(null),
    };

    const fail = (field: ResetField, message: string) => {
        const next: ResetErrors = {};
        next[field] = message;
        setErrors(next);
        refs[field].current?.focus();
    };

    const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        setServerError(null);
        if (!newPassword) {
            fail('newPassword', t('account.errors.passwordRequired'));
            return;
        }
        if (!isValidPassword(newPassword)) {
            fail('newPassword', t('account.errors.passwordRules'));
            return;
        }
        if (newPassword !== confirmPassword) {
            fail('confirmPassword', t('account.errors.passwordsNotEqual'));
            return;
        }
        setErrors({});
        setSubmitting(true);
        const result = await resetPassword({ token, newPassword });
        setSubmitting(false);
        if (result.sucesso) {
            toast.success(t('account.reset.success'));
            navigate('/account/login', { replace: true });
            return;
        }
        // 400 without `erros` = invalid/expired/used link; with `erros` = password rules of the API.
        if (result.status === 400 && !(result.erros && result.erros.length > 0)) {
            setLinkInvalid(true);
            return;
        }
        setServerError(authErrorMessage(t, result));
    };

    const requestNewLink = (
        <Button asChild variant="outline" size="sm" leftIcon={<FontAwesomeIcon icon={faEnvelope} aria-hidden="true" />}>
            <Link to="/account/recovery-password">{t('account.reset.requestNewLink')}</Link>
        </Button>
    );

    const blocked = !token || linkInvalid;

    return (
        <PageContainer variant="narrow">
            <BrandLogo className="mx-auto mb-8 h-10" />
            <Card as="section" aria-labelledby="reset-title">
                <CardContent className="flex flex-col gap-6">
                    <div className="text-center">
                        <h1 id="reset-title" tabIndex={-1} className="font-display text-2xl font-bold focus:outline-none">
                            {t('account.reset.title')}
                        </h1>
                        {!blocked && <p className="mt-1 text-sm text-muted-foreground">{t('account.reset.instruction')}</p>}
                    </div>

                    {blocked ? (
                        <Alert variant="danger" action={requestNewLink}>
                            {!token ? t('account.reset.missingToken') : t('account.errors.invalidResetLink')}
                        </Alert>
                    ) : (
                        <form noValidate onSubmit={handleSubmit} aria-labelledby="reset-title" className="flex flex-col gap-4">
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
                            <PasswordInput
                                ref={refs.newPassword}
                                id="reset-new-password"
                                autoComplete="new-password"
                                required
                                label={t('account.password.newLabel')}
                                hint={t('account.fields.passwordHint')}
                                placeholder={t('account.password.newPlaceholder')}
                                value={newPassword}
                                error={errors.newPassword}
                                onChange={(e) => setNewPassword(e.target.value)}
                            />
                            <PasswordInput
                                ref={refs.confirmPassword}
                                id="reset-confirm-password"
                                autoComplete="new-password"
                                required
                                label={t('account.password.confirmLabel')}
                                placeholder={t('account.password.confirmPlaceholder')}
                                value={confirmPassword}
                                error={errors.confirmPassword}
                                onChange={(e) => setConfirmPassword(e.target.value)}
                            />
                            <Button
                                type="submit"
                                variant="primary"
                                size="lg"
                                fullWidth
                                loading={submitting}
                                loadingText={t('loading')}
                                leftIcon={<FontAwesomeIcon icon={faSave} aria-hidden="true" />}
                            >
                                {t('account.reset.submit')}
                            </Button>
                        </form>
                    )}

                    <div className="flex justify-center border-t border-border pt-4">
                        <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faArrowLeft} aria-hidden="true" />}>
                            <Link to="/account/login">{t('account.reset.backToLogin')}</Link>
                        </Button>
                    </div>
                </CardContent>
            </Card>
        </PageContainer>
    );
};

export default ResetPasswordPage;
