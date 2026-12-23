/** 只发布真实器官的命名绑定资料；网格、材质及三平台资源包都复用原件。 */
import {readFileSync, writeFileSync} from 'node:fs';
import {makeOrganForms} from './forms_organs.mjs';

for (const source of makeOrganForms().filter(form => form.Controls.length)) {
  const path = new URL(`../../Content/ActionGeometry/${source.Id}.json`, import.meta.url);
  let text = readFileSync(path, 'utf8');
  const published = JSON.parse(text);
  if (published.Parts.length !== source.Parts.length || published.Parts.some((part, index) => part.Id !== source.Parts[index].Id))
    throw new Error(`${source.Id}: 部件结构已改变，请走完整资源构建`);
  published.Parts.forEach((part, i) => { part.Control = source.Parts[i].Control; });
  published.Controls = source.Controls;
  writeFileSync(path, JSON.stringify(published) + '\n');
  console.log(`${source.Id}: 已发布 ${source.Controls.length} 个真实部件控制`);
}
