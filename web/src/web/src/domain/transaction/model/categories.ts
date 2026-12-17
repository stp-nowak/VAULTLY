import type { TransactionCategory } from './types';

/** Every category in the order pickers show them; a record, so the compiler asks for each one the service adds. */
const positions: Record<TransactionCategory, number> = {
  groceries: 1,
  restaurants: 2,
  transport: 3,
  shopping: 4,
  housing: 5,
  bills: 6,
  subscriptions: 7,
  insurance: 8,
  health: 9,
  entertainment: 10,
  travel: 11,
  education: 12,
  salary: 13,
  other_income: 14,
  own_transfer: 15,
  personal_transfer: 16,
  savings_and_investments: 17,
  cash_withdrawal: 18,
  bank_fees: 19,
  other: 20,
};

export const transactionCategories = (Object.keys(positions) as TransactionCategory[]).sort(
  (a, b) => positions[a] - positions[b],
);

export function isTransactionCategory(value: unknown): value is TransactionCategory {
  return typeof value === 'string' && Object.hasOwn(positions, value);
}
