import { accountApi } from '../api/accountApi.js';

export const accountService = {
  async fetchAccounts(type, filters = {}) {
    try {
      const { role, status, search, ekyc } = filters;
      const response = await accountApi.getAccounts(type, role, status, search, ekyc);
      return response; // Assumes apiClient handles the extraction of data/errors or returns the full response object depending on the implementation
    } catch (error) {
      console.error(`Failed to fetch ${type} accounts:`, error);
      throw error;
    }
  },
  async getAccountDetail(id, type) {
    try {
      const response = await accountApi.getAccountDetail(id, type);
      if (response && response.success) {
        return response.data;
      }
      throw new Error(response.message || 'Failed to fetch account detail');
    } catch (error) {
      console.error('Error in getAccountDetail:', error);
      throw error;
    }
  },
  async updateAccountBasicInfo(code, type, data) {
    try {
      const response = await accountApi.updateAccountBasicInfo(code, type, data);
      return response && response.success;
    } catch (error) {
      console.error('Error in updateAccountBasicInfo:', error);
      throw error;
    }
  },
  async updateAccountStatus(code, type, status) {
    try {
      const response = await accountApi.updateAccountStatus(code, type, { status });
      return response && response.success;
    } catch (error) {
      console.error('Error in updateAccountStatus:', error);
      throw error;
    }
  },
  async updateCredibilityScore(code, score) {
    try {
      const response = await accountApi.updateCredibilityScore(code, { score });
      return response && response.success;
    } catch (error) {
      console.error('Error in updateCredibilityScore:', error);
      throw error;
    }
  },
  async createAccount(data) {
    try {
      const response = await accountApi.createAccount(data);
      if (response && response.success) {
        return response.data;
      }
      throw new Error(response.message || 'Failed to create account');
    } catch (error) {
      console.error('Error in createAccount:', error);
      throw error;
    }
  }
};
