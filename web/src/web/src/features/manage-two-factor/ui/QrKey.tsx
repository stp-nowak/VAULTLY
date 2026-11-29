import { Button } from '@vaultly/ui';
import { QRCodeSVG } from 'qrcode.react';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { groupKey } from '../lib/recoveryCodesFile';

interface QrKeyProps {
  /** The key for typing in. */
  secret: string;
  /** The `otpauth://` URI apps read from the QR code. */
  uri: string;
}

/** A new authenticator key as a QR code, and as text for apps that cannot scan. */
export function QrKey({ secret, uri }: QrKeyProps) {
  const { t } = useTranslation('features/manage-two-factor');
  const [copied, setCopied] = useState(false);

  const copy = async () => {
    await navigator.clipboard.writeText(secret);
    setCopied(true);
  };

  return (
    <div className="grid gap-3">
      <p>{t('setup.scan')}</p>
      {/* A light quiet zone keeps the code readable for cameras in the dark theme too. */}
      <div className="justify-self-center rounded-2xl bg-white p-3">
        <QRCodeSVG level="M" size={176} title={t('setup.qrLabel')} value={uri} />
      </div>
      <p className="text-sm text-muted">{t('setup.key')}</p>
      <div className="flex flex-wrap items-center gap-3">
        <code className="rounded-xl border border-line bg-surface px-3 py-2 font-mono tracking-wider break-all">
          {groupKey(secret)}
        </code>
        <Button onClick={() => void copy()} variant="ghost">
          {copied ? t('setup.keyCopied') : t('setup.copyKey')}
        </Button>
      </div>
    </div>
  );
}
