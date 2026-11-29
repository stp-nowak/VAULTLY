export const recoveryCodesFileName = 'vaultly-recovery-codes.txt';

/** The codes one per line under a short header, for the clipboard and the downloaded file. */
export function recoveryCodesText(header: string, codes: readonly string[]): string {
  return `${header}\n\n${codes.join('\n')}\n`;
}

/** Saves `text` as a file the browser downloads. */
export function downloadText(fileName: string, text: string): void {
  const url = URL.createObjectURL(new Blob([text], { type: 'text/plain;charset=utf-8' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}

/** Authenticator keys are easier to type in groups of four: `JBSW Y3DP EHPK 3PXP`. */
export function groupKey(key: string): string {
  return key.match(/.{1,4}/g)?.join(' ') ?? key;
}
