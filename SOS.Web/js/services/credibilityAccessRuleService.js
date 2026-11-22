import { credibilityAccessRuleApi } from "../api/credibilityAccessRuleApi.js";

function dataOf(response, operation) {
  if (response?.success !== true || response.data == null) {
    throw new Error(`Unexpected response while ${operation}.`);
  }
  return response.data;
}

export const credibilityAccessRuleService = {
  async list() {
    const rules = dataOf(await credibilityAccessRuleApi.list(), "loading access rules");
    if (!Array.isArray(rules)) throw new Error("The access rule list is invalid.");
    return rules;
  },
  async get(ruleId) {
    return dataOf(await credibilityAccessRuleApi.get(ruleId), "loading the access rule");
  },
  async history(ruleId) {
    const items = dataOf(await credibilityAccessRuleApi.history(ruleId), "loading rule history");
    if (!Array.isArray(items)) throw new Error("The access rule history is invalid.");
    return items;
  },
  async update(ruleId, request) {
    return dataOf(await credibilityAccessRuleApi.update(ruleId, request), "saving the access rule");
  },
};
