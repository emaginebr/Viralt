import { useEffect, useRef, useState, type FormEvent, type RefObject } from "react";
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from "react-router-dom";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import {
    faCalendarAlt, faCamera, faEnvelope, faLock, faRightToBracket, faSave, faUser, faUserPlus,
} from '@fortawesome/free-solid-svg-icons';
import { useAuth } from "../../hooks/useAuth";
import { useImage } from "../../hooks/useImage";
import { parseUtcDate } from "../../Services/apiHelpers";
import { isValidPassword } from "../../types/auth";
import { ImageModal, ImageTypeEnum } from "../../Components/ImageModal";
import PasswordInput from "../../Components/PasswordInput";
import BrandLogo from "../../Components/BrandLogo";
import { EMAIL_PATTERN, authErrorMessage, safeReturnUrl } from "../../Components/accountMessages";
import { Alert, Avatar, Button, Card, CardContent, Input, PageContainer } from "../../Components/ui";
import { BOLD_MARK, withBoldValue } from "../../Components/EmailConfirmationBanner";

type UserField = 'name' | 'email' | 'password' | 'confirmPassword';
type UserErrors = Partial<Record<UserField, string>>;

const FIELD_ORDER: UserField[] = ['name', 'email', 'password', 'confirmPassword'];
const NAME_MIN_LENGTH = 2;
const NAME_MAX_LENGTH = 120;

/**
 * Organizer account: sign-up at `/account/new-account` (anonymous) and profile at
 * `/account/edit-account` (behind RequireAuth).
 */
const UserPage = () => {
    const { t, i18n } = useTranslation();
    const navigate = useNavigate();
    const { pathname } = useLocation();
    const insertMode = pathname.endsWith('/new-account');
    // Feature 016: sign-up from a team invite comes back to it (`returnUrl`) with the e-mail suggested.
    const [queryParams] = useSearchParams();
    const rawReturnUrl = queryParams.get("returnUrl");
    const returnUrl = rawReturnUrl ? safeReturnUrl(rawReturnUrl) : null;
    const loginUrl = returnUrl ? `/account/login?returnUrl=${encodeURIComponent(returnUrl)}` : "/account/login";

    const { isAuthenticated, user, profile, register, loadProfile, updateProfile } = useAuth();
    const { userImage } = useImage();

    const [name, setName] = useState<string>("");
    const [email, setEmail] = useState<string>(() => (insertMode ? (queryParams.get("email") ?? "").trim() : ""));
    const [password, setPassword] = useState<string>("");
    const [confirmPassword, setConfirmPassword] = useState<string>("");
    const [errors, setErrors] = useState<UserErrors>({});
    const [serverError, setServerError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState<boolean>(false);
    const [showImageModal, setShowImageModal] = useState<boolean>(false);
    /** New e-mail just saved (feature 010): "Enviamos um link para o novo e-mail…" */
    const [emailChangedTo, setEmailChangedTo] = useState<string | null>(null);

    const refs: Record<UserField, RefObject<HTMLInputElement>> = {
        name: useRef<HTMLInputElement>(null),
        email: useRef<HTMLInputElement>(null),
        password: useRef<HTMLInputElement>(null),
        confirmPassword: useRef<HTMLInputElement>(null),
    };

    // Profile: fill the form from the session right away, then refresh from GET /me.
    useEffect(() => {
        if (insertMode || !isAuthenticated) return;
        if (user) {
            setName(user.name);
            setEmail(user.email);
        }
        loadProfile().then((result) => {
            if (!result.sucesso && result.status !== 401) {
                setServerError(authErrorMessage(t, result, { 404: 'account.profile.loadFailed' }));
            }
        });
        // Runs once per mode: reloading on every session change would overwrite what is being typed.
        // eslint-disable-next-line react-hooks/exhaustive-deps
    }, [insertMode, isAuthenticated]);

    useEffect(() => {
        if (insertMode || !profile) return;
        setName(profile.name ?? "");
        setEmail(profile.email ?? "");
    }, [insertMode, profile]);

    if (insertMode && isAuthenticated && !submitting) {
        return <Navigate to={returnUrl ?? "/account/edit-account"} replace />;
    }

    const validate = (): UserErrors => {
        const next: UserErrors = {};
        const trimmedName = name.trim();
        if (trimmedName.length < NAME_MIN_LENGTH || trimmedName.length > NAME_MAX_LENGTH) {
            next.name = t('account.errors.nameRequired');
        }
        const trimmedEmail = email.trim();
        if (!trimmedEmail) next.email = t('account.errors.emailRequired');
        else if (!EMAIL_PATTERN.test(trimmedEmail)) next.email = t('account.errors.emailInvalid');
        if (insertMode) {
            if (!password) next.password = t('account.errors.passwordRequired');
            else if (!isValidPassword(password)) next.password = t('account.errors.passwordRules');
            if (password && confirmPassword !== password) next.confirmPassword = t('account.errors.passwordsNotEqual');
        }
        return next;
    };

    const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        setServerError(null);
        const next = validate();
        setErrors(next);
        const firstInvalid = FIELD_ORDER.find((field) => next[field]);
        if (firstInvalid) {
            refs[firstInvalid].current?.focus();
            return;
        }

        setSubmitting(true);
        setEmailChangedTo(null);
        const data = { name: name.trim(), email: email.trim() };
        // Feature 010: a new e-mail must be confirmed again (the API sends the link).
        const previousEmail = (profile?.email ?? user?.email ?? '').trim().toLowerCase();
        const emailChanged = !insertMode && previousEmail !== '' && previousEmail !== data.email.toLowerCase();
        const result = insertMode
            ? await register({ ...data, password })
            : await updateProfile(data);

        if (result.sucesso && insertMode) {
            // `submitting` stays true so the "already signed in" redirect does not race this one.
            toast.success(t('account.register.success'));
            navigate(returnUrl ?? '/admin/dashboard', { replace: true });
            return;
        }
        setSubmitting(false);
        if (result.sucesso) {
            if (emailChanged) {
                // Inline (not a toast): the organizer needs time to read where the link went.
                setEmailChangedTo(data.email);
            } else {
                toast.success(t('account.profile.success'));
            }
            return;
        }
        if (result.status === 409) {
            setErrors({ email: t('account.errors.emailInUse') });
            refs.email.current?.focus();
            return;
        }
        setServerError(authErrorMessage(t, result));
    };

    const formatDate = (value: string | null | undefined): string => {
        const time = parseUtcDate(value);
        if (Number.isNaN(time)) return "";
        return new Intl.DateTimeFormat(i18n.language, { dateStyle: 'long' }).format(new Date(time));
    };

    const titleKey = insertMode ? 'account.register.title' : 'account.profile.title';
    const instructionKey = insertMode ? 'account.register.instruction' : 'account.profile.instruction';

    const form = (
        <form noValidate onSubmit={handleSubmit} aria-labelledby="user-title" className="flex flex-col gap-4">
            {emailChangedTo && (
                <Alert
                    variant="success"
                    title={t('auth.confirmEmail.savedTitle')}
                    dismissible
                    dismissLabel={t('shared.dismissAlert')}
                    onDismiss={() => setEmailChangedTo(null)}
                >
                    {withBoldValue(t('auth.confirmEmail.emailChanged', { email: BOLD_MARK }), emailChangedTo)}
                </Alert>
            )}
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
                ref={refs.name}
                id="user-name"
                autoComplete="name"
                required
                maxLength={NAME_MAX_LENGTH}
                label={t('account.fields.nameLabel')}
                leftIcon={<FontAwesomeIcon icon={faUser} />}
                placeholder={t('account.fields.namePlaceholder')}
                value={name}
                error={errors.name}
                onChange={(e) => setName(e.target.value)}
            />
            <Input
                ref={refs.email}
                id="user-email"
                type="email"
                autoComplete="email"
                inputMode="email"
                required
                label={t('account.fields.emailLabel')}
                leftIcon={<FontAwesomeIcon icon={faEnvelope} />}
                placeholder={t('account.fields.emailPlaceholder')}
                value={email}
                error={errors.email}
                onChange={(e) => setEmail(e.target.value)}
            />
            {insertMode ? (
                <>
                    <PasswordInput
                        ref={refs.password}
                        id="user-password"
                        autoComplete="new-password"
                        required
                        label={t('account.fields.passwordLabel')}
                        hint={t('account.fields.passwordHint')}
                        placeholder={t('account.fields.passwordPlaceholder')}
                        value={password}
                        error={errors.password}
                        onChange={(e) => setPassword(e.target.value)}
                    />
                    <PasswordInput
                        ref={refs.confirmPassword}
                        id="user-confirm-password"
                        autoComplete="new-password"
                        required
                        label={t('account.fields.confirmPasswordLabel')}
                        placeholder={t('account.fields.confirmPasswordPlaceholder')}
                        value={confirmPassword}
                        error={errors.confirmPassword}
                        onChange={(e) => setConfirmPassword(e.target.value)}
                    />
                </>
            ) : (
                <Input
                    id="user-created-at"
                    label={t('account.profile.createdAtLabel')}
                    leftIcon={<FontAwesomeIcon icon={faCalendarAlt} />}
                    readOnly
                    value={formatDate(profile?.createdAt)}
                />
            )}
            <div className="flex flex-col-reverse gap-2 border-t border-border pt-4 sm:flex-row sm:justify-between">
                {insertMode ? (
                    <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faRightToBracket} aria-hidden="true" />}>
                        <Link to={loginUrl}>{t('account.register.haveAccount')}</Link>
                    </Button>
                ) : (
                    <Button asChild variant="ghost" leftIcon={<FontAwesomeIcon icon={faLock} aria-hidden="true" />}>
                        <Link to="/account/change-password">{t('change_password')}</Link>
                    </Button>
                )}
                <Button
                    type="submit"
                    variant="primary"
                    loading={submitting}
                    loadingText={t('loading')}
                    leftIcon={<FontAwesomeIcon icon={insertMode ? faUserPlus : faSave} aria-hidden="true" />}
                    className="w-full sm:w-auto"
                >
                    {insertMode ? t('account.register.submit') : t('buttons.save')}
                </Button>
            </div>
        </form>
    );

    const heading = (
        <div className={insertMode ? "text-center" : undefined}>
            <h1 id="user-title" tabIndex={-1} className="font-display text-2xl font-bold focus:outline-none">
                {t(titleKey)}
            </h1>
            <p className="mt-1 text-sm text-muted-foreground">{t(instructionKey)}</p>
        </div>
    );

    if (insertMode) {
        return (
            <PageContainer variant="narrow">
                <BrandLogo className="mx-auto mb-8 h-10" />
                <Card as="section" aria-labelledby="user-title">
                    <CardContent className="flex flex-col gap-6">
                        {heading}
                        {form}
                    </CardContent>
                </Card>
            </PageContainer>
        );
    }

    return (
        <>
            <ImageModal
                Image={ImageTypeEnum.User}
                show={showImageModal}
                onClose={() => setShowImageModal(false)}
            />
            <PageContainer>
                <Card as="section" aria-labelledby="user-title" className="mx-auto max-w-4xl">
                    <CardContent className="grid gap-8 md:grid-cols-4">
                        <div className="flex flex-col items-center gap-4 md:col-span-1">
                            <Avatar name={name || user?.name} src={userImage} size="lg" />
                            <Button
                                variant="outline"
                                leftIcon={<FontAwesomeIcon icon={faCamera} aria-hidden="true" />}
                                onClick={() => setShowImageModal(true)}
                            >
                                {t('account.profile.changeImage')}
                            </Button>
                        </div>
                        <div className="flex flex-col gap-6 md:col-span-3">
                            {heading}
                            {form}
                        </div>
                    </CardContent>
                </Card>
            </PageContainer>
        </>
    );
};

export default UserPage;
