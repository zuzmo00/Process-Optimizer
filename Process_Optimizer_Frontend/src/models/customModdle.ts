// Custom Moddle extension defining 'time', 'price', and 'branchType' as attributes on BPMN elements
export const customModdle = {
  name: 'ProcessOptimizer',
  prefix: 'optimizer',
  uri: 'http://process-optimizer.com/schema/1.0/bpmn',
  xml: {
    tagAlias: 'lowerCase',
  },
  types: [
    {
      name: 'OptimizedElement',
      isAbstract: true,
      extends: ['bpmn:BaseElement'],
      properties: [
        {
          name: 'time',
          isAttr: true,
          type: 'String',
        },
        {
          name: 'price',
          isAttr: true,
          type: 'String',
        },
        {
          name: 'branchType',
          isAttr: true,
          type: 'String',
        },
      ],
    },
  ],
};


export const backendModdle = {
  name: 'BackendMetrics',
  prefix: 'po',
  uri: 'http://projectoptimizer.app/schema/bpmn/1.0',
  types: [{
    name: 'Metrics', isAbstract: true, extends: ['bpmn:FlowNode'],
    properties: ['duration', 'cost'].map(name => ({ name, isAttr: true, type: 'String' })),
  }],
};
