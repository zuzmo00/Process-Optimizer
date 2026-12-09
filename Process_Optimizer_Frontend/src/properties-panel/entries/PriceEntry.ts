import { useService } from 'bpmn-js-properties-panel';
import { TextFieldEntry } from '@bpmn-io/properties-panel';

export function PriceEntry(props: any) {
  const { element, id } = props;
  const modeling = useService('modeling');
  const debounce = useService('debounceInput');
  const translate = useService('translate');

  const getValue = () => element.businessObject.price ?? element.businessObject.cost ?? '';

  const setValue = (value: string) => {
    modeling.updateProperties(element, {
      price: value || undefined,
      cost: undefined,
    });
  };

  return TextFieldEntry({
    element,
    id,
    label: translate ? translate('Price') : 'Price',
    description: 'Execution cost (e.g. $50, 100 EUR)',
    getValue,
    setValue,
    debounce,
  });
}
