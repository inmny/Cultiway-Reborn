// 与网页共用种子和编排算法。这里只处理命令行的文件输入和输出。
import { readFileSync } from 'node:fs';
import { choices, generate } from './roll.mjs';

const [, , catalog, seed] = process.argv;
const pool = choices(JSON.parse(readFileSync(catalog, 'utf8')));
process.stdout.write(JSON.stringify(generate(pool, Number(seed))));
