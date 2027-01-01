const {test} = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname, '../../src/InsightKeyHaven.BrowserExtension/content/content.js'), 'utf8');
function submitAndSave(response, lastError) {
  const handlers = {};
  const buttons = {};
  let prompt;
  const document = {
    title: 'Synthetic', getElementById: () => null, querySelectorAll: () => [],
    addEventListener: (event, fn) => handlers[event] = fn,
    createElement: () => ({innerHTML: '', style: {}, querySelector: selector => buttons[selector] ??= {addEventListener: (event, fn) => buttons[selector][event] = fn}, remove() {}}),
    body: {appendChild: el => prompt = el}
  };
  const runtime = {lastError, onMessage: {addListener() {}}, sendMessage: (_, cb) => cb(response)};
  vm.runInNewContext(source, {document, window: {location: {href:'https://example.test', hostname:'example.test'}}, chrome: {runtime, storage: {local: {get: (_, cb) => cb({})}}}, MutationObserver: class {observe() {}}, setTimeout() {}});
  const form = {tagName:'FORM', querySelectorAll: selector => selector === 'input[type="password"]' ? [{value:'synthetic', form}] : []};
  handlers.submit({target:form});
  buttons['.ikh-btn-save'].click();
  return prompt;
}
for (const [label, response, error] of [['locked',{status:'error', error:'Vault is locked'}], ['offline',undefined,{message:'disconnected'}], ['empty',{}], ['false',{status:'ok',success:false}]]) {
  test(`save prompt reports ${label} failure`, () => {
    const prompt = submitAndSave(response,error);
    assert.doesNotMatch(prompt.innerHTML, /Successfully saved/);
    assert.match(prompt.textContent || prompt.innerHTML, /Unable to save/i);
  });
}
test('save prompt confirms actual persisted success', () => assert.match(submitAndSave({status:'ok',success:true}).innerHTML, /Successfully saved/));
