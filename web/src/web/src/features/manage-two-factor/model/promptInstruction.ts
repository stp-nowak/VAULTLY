import type { TwoFactorPrompt } from '@/domain/identity';

export interface PromptInstruction {
  /** Where a code went; empty for prompts that sent nothing. */
  destination: string;
  key: 'prompts.codeSent' | 'prompts.enterGeneratedCode' | 'setup.enterCode';
}

const keys: Record<TwoFactorPrompt['kind'], PromptInstruction['key']> = {
  code_sent: 'prompts.codeSent',
  enter_generated_code: 'prompts.enterGeneratedCode',
  scan_qr_code: 'setup.enterCode',
};

/** What to tell the user to type, by prompt kind (namespace `features/manage-two-factor`). */
export function promptInstruction(prompt: TwoFactorPrompt): PromptInstruction {
  return { destination: prompt.kind === 'code_sent' ? prompt.destination : '', key: keys[prompt.kind] };
}
