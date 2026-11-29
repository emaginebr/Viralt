import { forwardRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faEye, faEyeSlash, faLock } from '@fortawesome/free-solid-svg-icons';
import { Button } from './ui/Button';
import { Input, type InputProps } from './ui/Input';

export type PasswordInputProps = Omit<InputProps, 'type' | 'rightAddon'>;

/** Password field with a lock icon and a show/hide toggle (aria-pressed), on top of ui/Input. */
export const PasswordInput = forwardRef<HTMLInputElement, PasswordInputProps>((props, ref) => {
  const { t } = useTranslation();
  const [visible, setVisible] = useState(false);

  return (
    <Input
      ref={ref}
      leftIcon={<FontAwesomeIcon icon={faLock} />}
      {...props}
      type={visible ? 'text' : 'password'}
      rightAddon={
        <Button
          variant="outline"
          size="icon"
          aria-pressed={visible}
          aria-label={visible ? t('shared.hidePassword') : t('shared.showPassword')}
          aria-controls={props.id}
          onClick={() => setVisible((value) => !value)}
        >
          <FontAwesomeIcon icon={visible ? faEyeSlash : faEye} aria-hidden="true" />
        </Button>
      }
    />
  );
});

PasswordInput.displayName = 'PasswordInput';

export default PasswordInput;
