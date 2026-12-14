// "Download the practice database": the SQL course's ShopDB script, made ready to run in
// SQL Server Management Studio (or VS Code). Running it creates ShopDB with all its tables and
// rows; running it again puts everything back the way it was at the start of the course.
import { fetchDatabaseScript } from '@/services/contentService'

export function fullDatabaseScript(tables) {
  return [
    '-- ShopDB, the practice database of the SQL course.',
    '-- Run this whole script once (press F5 in SSMS). Run it again at any time to start fresh:',
    '-- it deletes ShopDB and builds it again with the original rows.',
    'USE master;',
    'GO',
    "IF DB_ID('ShopDB') IS NOT NULL",
    'BEGIN',
    '    ALTER DATABASE ShopDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;  -- close other windows using it',
    '    DROP DATABASE ShopDB;',
    'END',
    'GO',
    'CREATE DATABASE ShopDB;',
    'GO',
    'USE ShopDB;',
    'GO',
    '',
    tables.trimEnd(),
    '',
    "PRINT 'ShopDB is ready.';",
    '',
  ].join('\r\n')
}

export async function downloadPracticeDatabase(course) {
  const tables = await fetchDatabaseScript(course)
  if (!tables) throw new Error('This course has no practice database.')
  const blob = new Blob([fullDatabaseScript(tables).replace(/\r?\n/g, '\r\n')], { type: 'text/plain;charset=utf-8' })
  const link = document.createElement('a')
  link.href = URL.createObjectURL(blob)
  link.download = 'ShopDB.sql'
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 1000)
}
