import path from 'node:path';

const solutionsByFolder = {
  'core/': 'core/src/Vaultly.Core.slnx',
  'auth/src/': 'auth/src/Vaultly.Auth.slnx',
  'gateway/': 'gateway/src/Vaultly.Gateway.slnx',
  'accounts/': 'accounts/src/Vaultly.Accounts.slnx',
  'transactions/': 'transactions/src/Vaultly.Transactions.slnx',
  'web/src/api/': 'web/src/api/Vaultly.Web.Api.slnx',
};

const solutionOf = (file) => Object.entries(solutionsByFolder).find(([folder]) => file.startsWith(folder))?.[1];

// Import ordering is a style rule, so it needs the loaded solution, not just the files.
function dotnetFormat(absoluteFiles) {
  const filesBySolution = {};
  for (const file of absoluteFiles.map((absolute) => path.relative(process.cwd(), absolute).replaceAll('\\', '/'))) {
    const solution = solutionOf(file);
    if (solution) (filesBySolution[solution] ??= []).push(file);
  }
  return Object.entries(filesBySolution).flatMap(([solution, files]) => {
    const include = files.map((file) => `"${file}"`).join(' ');
    return [
      `dotnet format whitespace ${solution} --include ${include}`,
      `dotnet format style ${solution} --include ${include}`,
    ];
  });
}

export default {
  '{packages,web/src/web,auth/web}/**/*.{ts,tsx,js,mjs,cjs,css,html,json}': 'prettier --write',
  '*.cs': dotnetFormat,
};
