import { useRef, useState, type FormEvent, type RefObject } from "react";
import { Link } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faEnvelope, faSave, faUserPen } from '@fortawesome/free-solid-svg-icons';
import { useAuth } from "../../hooks/useAuth";
import { isValidPassword } from "../../types/auth";
import PasswordInput from "../../Components/PasswordInput";
import { authErrorMessage } from "../../Components/accountMessages";
import { Alert, Button, Card, CardContent, Input, PageContainer } from "../../Components/ui";

type PasswordField = 'currentPassword' | 'newPassword' | 'confirmPassword';
type PasswordErrors = Partial<Record<PasswordField, string>>;

/** Password change of the signed-in organizer (behind RequireAuth); the current password is required. */
const PasswordPage = () => {
    const { t } = useTranslation();
    const { user, changePassword } = useAuth();

    const [currentPassword, setCurrentPassword] = useState<string>("");
    const [newPassword, setNewPassword] = useState<string>("");
    const [confirmPassword, setConfirmPassword] = useState<string>("");
    const [errors, setErrors] = useState<PasswordErrors>({});
    const [serverError, setServerError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState<boolean>(false);

    const refs: Record<PasswordField, RefObject<HTMLInputElement>> = {
        currentPassword: useRef<HTMLInputElement>(null),
        newPassword: useRef<HTMLInputElement>(null),
        confirmPassword: useRef<HTMLInputElement>(null),
    };

    const fail = (field: PasswordField, message: string) => {
        const next: PasswordErrors = {};
        next[field] = message;
        setErrors(next);
        refs[field].current?.focus();
    };

    const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        setServerError(null);
        if (!currentPassword) {
            fail('currentPassword', t('account.password.currentRequired'));
            return;
        }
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
        const result = await changePassword({ currentPassword, newPassword });
        setSubmitting(false);
        if (result.sucesso) {
            toast.success(t('account.password.success'));
            setCurrentPassword("");
            setNewPassword("");
            setConfirmPassword("");
            return;
        }
        // 400 = wrong current password (a validation 400 lists `erros`, shown as they come).
        if (result.status === 400 && !(result.erros && result.erros.length > 0)) {
            fail('currentPassword', t('account.errors.wrongCurrentPassword'));
            return;
        }
        setServerError(authErrorMessage(t, result));
    };

    return (
        <PageContainer variant="narrow">
            <Card as="section" aria-labelledby="password-title">
                <CardContent className="flex flex-col gap-6">
                    <div className="text-center">
                        <h1 id="password-title" tabIndex={-1} className="font-display text-2xl font-bold focus:outline-none">
                            {t('account.password.title')}
                        </h1>
                        <p className="mt-1 text-sm text-muted-foreground">{t('account.password.instruction')}</p>
                    </div>

                    <form noValidate onSubmit={handleSubmit} aria-labelledby="password-title" className="flex flex-col gap-4">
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
                        {/* Lets password managers associate the new password with the account. */}
                        <Input
                            id="password-email"
                            type="email"
                            autoComplete="username"
                            label={t('account.fields.emailLabel')}
                            leftIcon={<FontAwesomeIcon icon={faEnvelope} />}
                            readOnly
                            value={user?.email ?? ""}
                        />
                        <PasswordInput
                            ref={refs.currentPassword}
                            id="password-current"
                            autoComplete="current-password"
                            required
                            label={t('account.password.currentLabel')}
                            placeholder={t('account.password.currentPlaceholder')}
                            value={currentPassword}
                            error={errors.currentPassword}
                            onChange={(e) => setCurrentPassword(e.target.value)}
                        />
                        <PasswordInput
                            ref={refs.newPassword}
                            id="password-new"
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
                            id="password-confirm"
                            autoComplete="new-password"
                            required
                            label={t('account.password.confirmLabel')}
                            placeholder={t('account.password.confirmPlaceholder')}
                            value={confirmPassword}
                            error={errors.confirmPassword}
                            onChange={(e) => setConfirmPassword(e.target.value)}
                        />

                        <div className="flex flex-col-reverse gap-2 border-t border-border pt-4 sm:flex-row sm:justify-between">
                            <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faUserPen} aria-hidden="true" />}>
                                <Link to="/account/edit-account">{t('edit_account')}</Link>
                            </Button>
                            <Button
                                type="submit"
                                variant="primary"
                                loading={submitting}
                                loadingText={t('loading')}
                                leftIcon={<FontAwesomeIcon icon={faSave} aria-hidden="true" />}
                            >
                                {t('account.password.submit')}
                            </Button>
                        </div>
                    </form>
                </CardContent>
            </Card>
        </PageContainer>
    );
};

export default PasswordPage;
