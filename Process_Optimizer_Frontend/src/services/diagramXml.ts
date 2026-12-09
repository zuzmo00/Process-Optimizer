import type { Settings } from './api';
import { customModdle, backendModdle } from '../models/customModdle';

const minutes = { Minutes: 1, Hours: 60, Days: 1440, Weeks: 10080 };
const factors: Record<string, number> = {};
for (const [unit, aliases] of Object.entries({
  Minutes: 'm min mins minute minutes', Hours: 'h hr hrs hour hours',
  Days: 'd day days', Weeks: 'w wk wks week weeks',
})) {
  for (const alias of aliases.split(' ')) factors[alias] = minutes[unit as Settings['timeUnit']];
}

// Mirror MetricTextConverter for layout-preserving XML saves. Invalid text
// goes to the API unchanged so its validator can report DV-09.
function duration(text: string, unit: Settings['timeUnit']) {
  const part = /\s*(\d+(?:\.\d+)?)\s*([a-z]+)/iy;
  let total = 0;
  while (part.lastIndex < text.length) {
    const match = part.exec(text);
    if (!match) return text;
    const factor = factors[match[2].toLowerCase()];
    if (!factor) return text;
    total += Number(match[1]) * factor;
  }
  return String(Math.round(total / minutes[unit] * 1e6) / 1e6);
}

function cost(text: string, currency: string) {
  const match = /^([A-Za-z]{3}|[$€£])?\s*(\d+(?:\.\d+)?)\s*([A-Za-z]{3}|[$€£])?$/.exec(text);
  if (!match || !!match[1] === !!match[3]) return text;
  const symbols: Record<string, string> = { '$': 'USD', '€': 'EUR', '£': 'GBP' };
  const marker = (match[1] || match[3]).toUpperCase();
  return (symbols[marker] ?? marker) === currency ? match[2] : text;
}

export function prepareXml(xml: string, settings: Settings) {
  const doc = new DOMParser().parseFromString(xml, 'application/xml');
  if (doc.querySelector('parsererror')) throw new Error('Could not serialize the diagram.');
  for (const node of doc.getElementsByTagNameNS('http://www.omg.org/spec/BPMN/20100524/MODEL', '*')) {
    const time = node.getAttributeNS(customModdle.uri, 'time')?.trim();
    const price = node.getAttributeNS(customModdle.uri, 'price')?.trim();
    if (time) node.setAttributeNS(backendModdle.uri, 'po:duration', duration(time, settings.timeUnit));
    if (price) node.setAttributeNS(backendModdle.uri, 'po:cost', cost(price, settings.currency));
  }
  return new XMLSerializer().serializeToString(doc);
}
