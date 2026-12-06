// T018 (feature 007): ImageUpload (docs/design/components.md §23) — states, progress, cancel,
// keyboard, aria-live, remove, error keeping the previous value and no URL field.
import { useState } from 'react';
import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ImageUpload, type ImageUploadProps } from '../Components/ui/ImageUpload';
import { ImageUploadError, MAX_IMAGE_BYTES } from '../Services/imageService';
import type { CampaignImageUpload, ImageUploadOptions, ImageValue } from '../types/image';

// react-i18next: t() returns the key (the interpolation values are ignored).
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const KEY = 'campaigns/7/0123456789abcdef0123456789abcdef.png';
const URL_OK = 'https://cdn.example/viralt/campaigns/7/0123456789abcdef0123456789abcdef.png';

interface PendingUpload {
  file: File;
  options: ImageUploadOptions;
  resolve: (value: CampaignImageUpload) => void;
  reject: (reason: unknown) => void;
}

/** Upload stub: each call stays pending until the test settles it; aborting rejects with `aborted`. */
const createUploadStub = () => {
  const calls: PendingUpload[] = [];
  const upload = vi.fn((file: File, options: ImageUploadOptions) =>
    new Promise<CampaignImageUpload>((resolve, reject) => {
      options.signal?.addEventListener('abort', () => reject(new ImageUploadError('aborted')));
      calls.push({ file, options, resolve, reject });
    }));
  return { upload, calls };
};

type HarnessProps = Partial<ImageUploadProps> & { initial?: ImageValue | null };

/** Controlled field, as the builder uses it. */
const Harness = ({ initial = null, onChange, ...props }: HarnessProps) => {
  const [value, setValue] = useState<ImageValue | null>(initial);
  return (
    <ImageUpload
      id="logo"
      label="Logo"
      hint="JPG, PNG, GIF ou WEBP, até 5 MB."
      aspect="logo"
      {...props}
      value={value}
      onChange={(next) => {
        setValue(next);
        onChange?.(next);
      }}
    />
  );
};

const pngFile = (name: string = 'logo.png'): File => new File(['png'], name, { type: 'image/png' });
const fileInput = (): HTMLInputElement => screen.getByLabelText('Logo') as HTMLInputElement;
const liveRegion = (container: HTMLElement): HTMLElement => container.querySelector('[aria-live="polite"]') as HTMLElement;

describe('ImageUpload', () => {
  it('empty: a file input with the 4 image types, the hint and no URL field', () => {
    const { container } = render(<Harness upload={createUploadStub().upload} />);

    const input = fileInput();
    expect(input).toHaveAttribute('type', 'file');
    expect(input).toHaveAttribute('accept', 'image/jpeg,image/png,image/gif,image/webp');
    expect(input).not.toHaveAttribute('multiple');
    expect(input).toHaveAccessibleDescription('JPG, PNG, GIF ou WEBP, até 5 MB.');
    expect(screen.getByText('imageUpload.choose')).toBeInTheDocument();
    expect(container.querySelector('input[type="url"]')).toBeNull();
    expect(container.querySelector('input[type="text"]')).toBeNull();
  });

  it('uploading: progressbar, aria-live start, onUploadingChange(true) then the image on success', async () => {
    const user = userEvent.setup();
    const { upload, calls } = createUploadStub();
    const onUploadingChange = vi.fn();
    const onChange = vi.fn();
    const { container } = render(<Harness upload={upload} onUploadingChange={onUploadingChange} onChange={onChange} />);

    await user.upload(fileInput(), pngFile());

    expect(upload).toHaveBeenCalledTimes(1);
    expect(onUploadingChange).toHaveBeenLastCalledWith(true);
    expect(liveRegion(container)).toHaveTextContent('imageUpload.announceStart');
    const bar = screen.getByRole('progressbar', { name: 'Logo' });
    // Total not known yet: indeterminate.
    expect(bar).not.toHaveAttribute('aria-valuenow');
    expect(screen.getByText('imageUpload.uploadingIndeterminate')).toBeInTheDocument();

    act(() => calls[0].options.onProgress?.(45));
    expect(bar).toHaveAttribute('aria-valuenow', '45');
    expect(bar).toHaveAttribute('aria-valuetext', '45%');

    await act(async () => calls[0].resolve({ key: KEY, url: URL_OK }));

    await waitFor(() => expect(onUploadingChange).toHaveBeenLastCalledWith(false));
    expect(onChange).toHaveBeenCalledWith({ key: KEY, url: URL_OK });
    await waitFor(() => expect(screen.queryByRole('progressbar')).not.toBeInTheDocument());
    expect(screen.getByRole('img', { name: 'imageUpload.thumbAlt' })).toHaveAttribute('src', URL_OK);
    // Original file name + "Enviada agora".
    expect(screen.getByText('logo.png')).toBeInTheDocument();
    expect(screen.getByText('imageUpload.justUploaded')).toBeInTheDocument();
    expect(liveRegion(container)).toHaveTextContent('imageUpload.announceSuccess');
    // Focus goes to "Trocar" (§23.5).
    await waitFor(() => expect(screen.getByRole('button', { name: 'imageUpload.replaceLabel' })).toHaveFocus());
  });

  it('cancel aborts the upload, keeps the field empty and announces it', async () => {
    const user = userEvent.setup();
    const { upload, calls } = createUploadStub();
    const onUploadingChange = vi.fn();
    const onChange = vi.fn();
    const { container } = render(<Harness upload={upload} onUploadingChange={onUploadingChange} onChange={onChange} />);

    await user.upload(fileInput(), pngFile());
    await user.click(screen.getByRole('button', { name: 'imageUpload.cancelLabel' }));

    expect(calls[0].options.signal?.aborted).toBe(true);
    await waitFor(() => expect(onUploadingChange).toHaveBeenLastCalledWith(false));
    expect(onChange).not.toHaveBeenCalled();
    expect(screen.queryByRole('progressbar')).not.toBeInTheDocument();
    expect(screen.getByText('imageUpload.choose')).toBeInTheDocument();
    expect(liveRegion(container)).toHaveTextContent('imageUpload.announceCancel');
    await waitFor(() => expect(fileInput()).toHaveFocus());
  });

  it('with an image: thumbnail, "Trocar" and "Remover"; the input leaves the tab order', async () => {
    const user = userEvent.setup();
    render(<Harness upload={createUploadStub().upload} initial={{ key: KEY, url: URL_OK }} />);

    expect(screen.getByRole('img', { name: 'imageUpload.thumbAlt' })).toHaveAttribute('src', URL_OK);
    expect(screen.getByText('imageUpload.current')).toBeInTheDocument();
    expect(screen.getByText('imageUpload.saved')).toBeInTheDocument();
    expect(fileInput()).toHaveAttribute('tabindex', '-1');

    // Keyboard: Tab → Trocar → Remover (no stop on the hidden input).
    await user.tab();
    expect(screen.getByRole('button', { name: 'imageUpload.replaceLabel' })).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('button', { name: 'imageUpload.removeLabel' })).toHaveFocus();
  });

  it('empty: Tab stops on the file input (the drop zone draws the focus ring)', async () => {
    const user = userEvent.setup();
    render(<Harness upload={createUploadStub().upload} />);
    await user.tab();
    expect(fileInput()).toHaveFocus();
  });

  it('"Trocar" opens the file picker', async () => {
    const user = userEvent.setup();
    render(<Harness upload={createUploadStub().upload} initial={{ key: KEY, url: URL_OK }} />);
    const clickSpy = vi.spyOn(fileInput(), 'click');
    await user.click(screen.getByRole('button', { name: 'imageUpload.replaceLabel' }));
    expect(clickSpy).toHaveBeenCalled();
  });

  it('"Remover" clears the value without confirmation, announces it and focuses the drop zone', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    const { container } = render(
      <Harness upload={createUploadStub().upload} initial={{ key: KEY, url: URL_OK }} onChange={onChange} />,
    );

    await user.click(screen.getByRole('button', { name: 'imageUpload.removeLabel' }));

    expect(onChange).toHaveBeenCalledWith(null);
    expect(screen.queryByRole('img')).not.toBeInTheDocument();
    expect(liveRegion(container)).toHaveTextContent('imageUpload.announceRemoved');
    await waitFor(() => expect(fileInput()).toHaveFocus());
  });

  it('a legacy link is shown as the current image (no text field)', () => {
    const { container } = render(
      <Harness upload={createUploadStub().upload} initial={{ key: 'https://old.example/logo.png', url: null }} />,
    );
    expect(screen.getByRole('img', { name: 'imageUpload.thumbAlt' })).toHaveAttribute('src', 'https://old.example/logo.png');
    expect(screen.getByText('imageUpload.legacy')).toBeInTheDocument();
    expect(container.querySelector('input[type="url"]')).toBeNull();
  });

  it('API error: Alert (no role=alert), previous image kept, input invalid and described by the error', async () => {
    const user = userEvent.setup();
    const { upload, calls } = createUploadStub();
    const onChange = vi.fn();
    const { container } = render(
      <Harness upload={upload} initial={{ key: KEY, url: URL_OK }} onChange={onChange} />,
    );

    // "Trocar" path: the hidden input receives the new file.
    await user.upload(fileInput(), pngFile('novo.png'));
    await act(async () => calls[0].reject(new ImageUploadError('server', 'Formato de imagem não suportado', 400)));

    await waitFor(() => expect(container.querySelector('#logo-error')).not.toBeNull());
    expect(onChange).not.toHaveBeenCalled();
    // Previous value kept.
    await waitFor(() => expect(screen.getByRole('img', { name: 'imageUpload.thumbAlt' })).toHaveAttribute('src', URL_OK));
    const alert = container.querySelector('#logo-error') as HTMLElement;
    expect(alert).toHaveTextContent('imageUpload.errorServer');
    expect(alert).toHaveTextContent('imageUpload.errorKeptPrevious');
    expect(alert).not.toHaveAttribute('role');
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(fileInput()).toHaveAttribute('aria-invalid', 'true');
    expect(fileInput().getAttribute('aria-describedby')).toContain('logo-error');
    expect(liveRegion(container)).toHaveTextContent('imageUpload.announceError');
    // 400: no "Tentar de novo".
    expect(screen.queryByRole('button', { name: 'imageUpload.retry' })).not.toBeInTheDocument();
  });

  it('server/network failure offers "Tentar de novo", which sends the same file again', async () => {
    const user = userEvent.setup();
    const { upload, calls } = createUploadStub();
    render(<Harness upload={upload} />);

    await user.upload(fileInput(), pngFile());
    await act(async () => calls[0].reject(new ImageUploadError('server', 'Falha ao armazenar a imagem', 502)));

    await user.click(await screen.findByRole('button', { name: 'imageUpload.retry' }));
    expect(upload).toHaveBeenCalledTimes(2);
    expect(calls[1].file.name).toBe('logo.png');
  });

  it('refuses a file larger than 5 MB in the browser, without uploading', async () => {
    const user = userEvent.setup();
    const { upload } = createUploadStub();
    const onUploadingChange = vi.fn();
    const { container } = render(<Harness upload={upload} onUploadingChange={onUploadingChange} />);

    const big = pngFile('grande.png');
    Object.defineProperty(big, 'size', { value: MAX_IMAGE_BYTES + 1 });
    await user.upload(fileInput(), big);

    expect(upload).not.toHaveBeenCalled();
    expect(onUploadingChange).not.toHaveBeenCalled();
    expect(container.querySelector('#logo-error')).toHaveTextContent('imageUpload.errorSize');
  });

  it('refuses an unsupported type in the browser', async () => {
    const user = userEvent.setup({ applyAccept: false });
    const { upload } = createUploadStub();
    const { container } = render(<Harness upload={upload} />);

    await user.upload(fileInput(), new File(['<svg/>'], 'x.svg', { type: 'image/svg+xml' }));

    expect(upload).not.toHaveBeenCalled();
    expect(container.querySelector('#logo-error')).toHaveTextContent('imageUpload.errorType');
  });
});
